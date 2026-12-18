using System;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Console;
using Autonomics.Seeder.Data;

using Npgsql;

using NpgsqlTypes;

namespace Autonomics.Seeder.Seeding;

/// <summary>
/// <c>app_settings</c>: the one row (<c>id = 1</c>) the first PUT fills in. The file, when the archive has one, wins when
/// its sections (as jsonb) or <c>updated_at</c> differ and the database row has no <c>updated_at</c> or an older one;
/// a database row saved at the same instant or later is kept (settings are user input, the database is their primary
/// copy). Without a file the row is untouched. The instant comes from the file, never from the run's clock, so a second
/// seed is a fixed point.
/// </summary>
internal sealed partial class AppSettingsTable : ISeedTable
{
	private const string Stage = "stage_app_settings";

	private static readonly string[] Sections = ["throttle", "run_classification", "targets", "strength", "training_calendar"];
	private static readonly string[] FileKeys = [.. Sections, "updated_at"];

	/// <inheritdoc />
	public string Name => "app_settings";

	/// <inheritdoc />
	public string CountSql => $"SELECT count(*) FROM {Name}";

	/// <inheritdoc />
	public string StagingSql => $"CREATE TEMP TABLE {Stage} (id integer, throttle jsonb, run_classification jsonb, targets jsonb, strength jsonb, training_calendar jsonb, updated_at timestamptz) ON COMMIT DROP";

	/// <inheritdoc />
	public string ClassifySql => SeedSql.Classify(Name, Stage, ["id"], FileKeys, "t.updated_at IS NOT NULL AND t.updated_at >= s.updated_at");

	/// <inheritdoc />
	public string MergeSql =>
		$"INSERT INTO {Name} (id, {string.Join(", ", FileKeys)}) SELECT id, {string.Join(", ", FileKeys)} FROM {Stage} ON CONFLICT (id) DO UPDATE SET {string.Join(", ", FileKeys.Select(k => $"{k} = excluded.{k}"))}"
		+ $" WHERE ({string.Join(", ", FileKeys.Select(k => $"{Name}.{k}"))}) IS DISTINCT FROM ({string.Join(", ", FileKeys.Select(k => $"excluded.{k}"))}) AND ({Name}.updated_at IS NULL OR {Name}.updated_at < excluded.updated_at)";

	/// <inheritdoc />
	public string KeptReason(long kept) => "database is newer";

	/// <inheritdoc />
	public int Total(ArchiveListing listing) => listing.AppSettings is null ? 0 : 1;

	/// <inheritdoc />
	public async Task StageAsync(NpgsqlConnection connection, ArchiveLayout layout, ArchiveListing listing, ProgressScope progress, CancellationToken cancellationToken)
	{
		if (listing.AppSettings is not { } path)
		{
			return;
		}

		var display = layout.Display(path);
		using var document = await SettingsJson.ReadAsync(path, display, FileKeys, cancellationToken).ConfigureAwait(false);
		var root = document.RootElement;
		foreach (var section in Sections)
		{
			if (root.GetProperty(section).ValueKind != JsonValueKind.Object)
			{
				throw new ArchiveInvalidException($"{display} holds a {section} that is not a JSON object.");
			}
		}

		var instant = root.GetProperty("updated_at");
		if (instant.ValueKind != JsonValueKind.String
			|| !InstantWithOffset().IsMatch(instant.GetString()!)
			|| !DateTimeOffset.TryParse(instant.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var updatedAt))
		{
			throw new ArchiveInvalidException($"{display} holds an updated_at that is not an ISO 8601 instant with an offset.");
		}

		await using var command = new NpgsqlCommand($"INSERT INTO {Stage} (id, throttle, run_classification, targets, strength, training_calendar, updated_at) VALUES (1, @throttle, @run_classification, @targets, @strength, @training_calendar, @updated_at)", connection);
		foreach (var section in Sections)
		{
			command.Parameters.Add(new NpgsqlParameter(section, NpgsqlDbType.Jsonb) { Value = root.GetProperty(section).GetRawText() });
		}

		command.Parameters.Add(new NpgsqlParameter("updated_at", NpgsqlDbType.TimestampTz) { Value = updatedAt.ToUniversalTime() });
		await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
		progress.Advance();
	}

	[GeneratedRegex(@"^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d(\.\d{1,6})?(Z|[+-]\d\d:\d\d)$")]
	internal static partial Regex InstantWithOffset();
}
