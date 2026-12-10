using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Console;
using Autonomics.Seeder.Data;

using Npgsql;

using NpgsqlTypes;

namespace Autonomics.Seeder.Seeding;

/// <summary>
/// <c>hr_zone_profiles</c>: insert-only by <c>valid_from</c> (a profile the API replaced is refused until <c>db-sync</c> rewrites its file). A profile the
/// database already holds with the same values is unchanged; a file whose date exists with other values refuses the run.
/// Each file is staged into a copy of the table's constraints, so a broken CHECK names the file, in a dry run too.
/// </summary>
internal sealed class HrZoneProfileTable : ISeedTable
{
	private const string Stage = "stage_hr_zone_profiles";
	private const string CheckViolation = "23514";

	private static readonly string[] IntegerColumns = ["max_hr_bpm", "resting_hr_bpm", "z1_floor", "z2_floor", "z3_floor", "z4_floor", "z5_floor"];
	private static readonly string[] Columns = [.. IntegerColumns, "method", "note"];
	private static readonly string[] Methods = ["percent_max", "hrr", "garmin"];

	/// <inheritdoc />
	public string Name => "hr_zone_profiles";

	/// <inheritdoc />
	public string CountSql => $"SELECT count(*) FROM {Name}";

	/// <inheritdoc />
	public string StagingSql => $"CREATE TEMP TABLE {Stage} (LIKE {Name} INCLUDING CONSTRAINTS) ON COMMIT DROP; ALTER TABLE {Stage} DROP COLUMN id";

	/// <inheritdoc />
	public string ClassifySql => SeedSql.Classify(Name, Stage, ["valid_from"], Columns);

	// Ids follow the order of insertion, not the dates: a profile entered later for an earlier date gets a higher id, and nothing reads the id order.

	/// <inheritdoc />
	public string MergeSql => $"INSERT INTO {Name} (valid_from, {string.Join(", ", Columns)}) SELECT valid_from, {string.Join(", ", Columns)} FROM {Stage} ON CONFLICT (valid_from) DO NOTHING";

	/// <inheritdoc />
	public int Total(ArchiveListing listing) => listing.HrZoneProfiles.Count;

	/// <inheritdoc />
	public async Task StageAsync(NpgsqlConnection connection, ArchiveLayout layout, ArchiveListing listing, ProgressScope progress, CancellationToken cancellationToken)
	{
		foreach (var file in listing.HrZoneProfiles)
		{
			await StageFileAsync(connection, layout.Display(file.Path), file, cancellationToken).ConfigureAwait(false);
			progress.Advance();
		}

		var changed = $"({string.Join(", ", Columns.Select(c => $"t.{c}"))}) IS DISTINCT FROM ({string.Join(", ", Columns.Select(c => $"s.{c}"))})";
		await using var command = new NpgsqlCommand($"SELECT to_char(s.valid_from, 'YYYY-MM-DD') FROM {Stage} s JOIN {Name} t ON t.valid_from = s.valid_from WHERE {changed} ORDER BY s.valid_from", connection);
		await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
		if (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
		{
			var validFrom = DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture);
			throw new ArchiveInvalidException($"{layout.Display(layout.HrZoneProfilePath(validFrom))} differs from the profile the database holds for that date; the database was corrected after this archive was written, so run make db-sync first.");
		}
	}

	private static async Task StageFileAsync(NpgsqlConnection connection, string display, HrZoneProfileFile file, CancellationToken cancellationToken)
	{
		using var document = await SettingsJson.ReadAsync(file.Path, display, Columns, cancellationToken).ConfigureAwait(false);
		var root = document.RootElement;
		var values = new Dictionary<string, object>(StringComparer.Ordinal);
		foreach (var column in IntegerColumns)
		{
			var element = root.GetProperty(column);
			if (element.ValueKind != JsonValueKind.Number || !element.TryGetInt32(out var number))
			{
				throw new ArchiveInvalidException($"{display} holds a {column} that is not an integer.");
			}

			values[column] = number;
		}

		var method = root.GetProperty("method");
		if (method.ValueKind != JsonValueKind.String || !Methods.Contains(method.GetString(), StringComparer.Ordinal))
		{
			throw new ArchiveInvalidException($"{display} holds a method that is not one of {string.Join(", ", Methods)}.");
		}

		var note = root.GetProperty("note");
		if (note.ValueKind is not (JsonValueKind.String or JsonValueKind.Null))
		{
			throw new ArchiveInvalidException($"{display} holds a note that is neither text nor null.");
		}

		await using var command = new NpgsqlCommand($"INSERT INTO {Stage} (valid_from, {string.Join(", ", Columns)}) VALUES (@valid_from, {string.Join(", ", Columns.Select(c => $"@{c}"))})", connection);
		command.Parameters.Add(new NpgsqlParameter("valid_from", NpgsqlDbType.Date) { Value = file.ValidFrom });
		foreach (var column in IntegerColumns)
		{
			command.Parameters.Add(new NpgsqlParameter(column, NpgsqlDbType.Integer) { Value = values[column] });
		}

		command.Parameters.Add(new NpgsqlParameter("method", NpgsqlDbType.Text) { Value = method.GetString() });
		command.Parameters.Add(new NpgsqlParameter("note", NpgsqlDbType.Text) { Value = note.GetString() is { } text ? text : DBNull.Value });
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
