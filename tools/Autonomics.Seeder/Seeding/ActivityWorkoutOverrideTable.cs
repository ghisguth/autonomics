using System;
using System.Globalization;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Console;
using Autonomics.Seeder.Data;

using Npgsql;

using NpgsqlTypes;

namespace Autonomics.Seeder.Seeding;

/// <summary>
/// <c>activity_workout_overrides</c>: manual workout types, staged with the <c>app_settings</c> precedence (the file wins
/// when the database row has no <c>updated_at</c> or an older one; one saved at the same instant or later is kept, the
/// database being the primary copy of user input) but staged into a copy of the table's constraints, so an unknown
/// <c>workout_type</c> names its file, in a dry run too. Rows without a file are untouched; the instant comes from the
/// file, never from the run's clock, so a second seed is a fixed point.
/// </summary>
internal sealed class ActivityWorkoutOverrideTable : ISeedTable
{
	private const string Stage = "stage_activity_workout_overrides";
	private const string CheckViolation = "23514";

	private static readonly string[] FileKeys = ["updated_at", "workout_type"];

	/// <inheritdoc />
	public string Name => "activity_workout_overrides";

	/// <inheritdoc />
	public string CountSql => $"SELECT count(*) FROM {Name}";

	/// <inheritdoc />
	public string StagingSql => $"CREATE TEMP TABLE {Stage} (LIKE {Name} INCLUDING CONSTRAINTS) ON COMMIT DROP";

	/// <inheritdoc />
	public string ClassifySql => SeedSql.Classify(Name, Stage, ["activity_id"], ["workout_type"], "t.updated_at >= s.updated_at");

	/// <inheritdoc />
	public string MergeSql =>
		$"INSERT INTO {Name} (activity_id, workout_type, updated_at) SELECT activity_id, workout_type, updated_at FROM {Stage} ON CONFLICT (activity_id) DO UPDATE SET workout_type = excluded.workout_type, updated_at = excluded.updated_at"
		+ $" WHERE ({Name}.workout_type, {Name}.updated_at) IS DISTINCT FROM (excluded.workout_type, excluded.updated_at) AND {Name}.updated_at < excluded.updated_at";

	/// <inheritdoc />
	public string KeptReason(long kept) => "database is newer";

	/// <inheritdoc />
	public int Total(ArchiveListing listing) => listing.ActivityWorkoutOverrides.Count;

	/// <inheritdoc />
	public async Task StageAsync(NpgsqlConnection connection, ArchiveLayout layout, ArchiveListing listing, ProgressScope progress, CancellationToken cancellationToken)
	{
		foreach (var file in listing.ActivityWorkoutOverrides)
		{
			await StageFileAsync(connection, layout.Display(file.Path), file, cancellationToken).ConfigureAwait(false);
			progress.Advance();
		}
	}

	private static async Task StageFileAsync(NpgsqlConnection connection, string display, ActivityWorkoutOverrideFile file, CancellationToken cancellationToken)
	{
		using var document = await SettingsJson.ReadAsync(file.Path, display, FileKeys, cancellationToken).ConfigureAwait(false);
		var root = document.RootElement;
		var instant = root.GetProperty("updated_at");
		if (instant.ValueKind != JsonValueKind.String
			|| !AppSettingsTable.InstantWithOffset().IsMatch(instant.GetString()!)
			|| !DateTimeOffset.TryParse(instant.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var updatedAt))
		{
			throw new ArchiveInvalidException($"{display} holds an updated_at that is not an ISO 8601 instant with an offset.");
		}

		var workoutType = root.GetProperty("workout_type");
		if (workoutType.ValueKind != JsonValueKind.String)
		{
			throw new ArchiveInvalidException($"{display} holds a workout_type that is not text.");
		}

		await using var command = new NpgsqlCommand($"INSERT INTO {Stage} (activity_id, workout_type, updated_at) VALUES (@activity_id, @workout_type, @updated_at)", connection);
		command.Parameters.Add(new NpgsqlParameter("activity_id", NpgsqlDbType.Bigint) { Value = file.ActivityId });
		command.Parameters.Add(new NpgsqlParameter("workout_type", NpgsqlDbType.Text) { Value = workoutType.GetString() });
		command.Parameters.Add(new NpgsqlParameter("updated_at", NpgsqlDbType.TimestampTz) { Value = updatedAt.ToUniversalTime() });
		try
		{
			await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
		}
		catch (PostgresException ex) when (ex.SqlState == CheckViolation)
		{
			throw new ArchiveInvalidException($"{display} breaks the constraint {ex.ConstraintName}.", ex);
		}
	}
}
