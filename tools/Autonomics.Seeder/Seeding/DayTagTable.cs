using System;
using System.Collections.Generic;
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
/// <c>day_tags</c>: insert-only per date (a day whose tag set the API replaced is refused until <c>db-sync</c> rewrites its file).
/// A date the database already holds with the exact same tag set is unchanged; a file whose date exists with other tags refuses the run.
/// Each file is staged into a copy of the table's constraints, so an unknown tag breaks the CHECK and names the file, in a dry run too.
/// </summary>
internal sealed class DayTagTable : ISeedTable
{
	private const string Stage = "stage_day_tags";
	private const string CheckViolation = "23514";

	private static readonly string[] FileKeys = ["tags"];

	/// <inheritdoc />
	public string Name => "day_tags";

	/// <inheritdoc />
	public string CountSql => $"SELECT count(*) FROM {Name}";

	/// <inheritdoc />
	public string StagingSql => $"CREATE TEMP TABLE {Stage} (LIKE {Name} INCLUDING CONSTRAINTS) ON COMMIT DROP";

	/// <inheritdoc />
	public string ClassifySql => SeedSql.Classify(Name, Stage, ["date", "tag"], []);

	/// <inheritdoc />
	public string MergeSql => $"INSERT INTO {Name} (date, tag) SELECT date, tag FROM {Stage} ON CONFLICT (date, tag) DO NOTHING";

	/// <inheritdoc />
	public int Total(ArchiveListing listing) => listing.DayTags.Count;

	/// <inheritdoc />
	public async Task StageAsync(NpgsqlConnection connection, ArchiveLayout layout, ArchiveListing listing, ProgressScope progress, CancellationToken cancellationToken)
	{
		foreach (var file in listing.DayTags)
		{
			await StageFileAsync(connection, layout.Display(file.Path), file, cancellationToken).ConfigureAwait(false);
			progress.Advance();
		}

		// Both directions are checked because day_tags replaces a day's whole set: a staged tag missing from the database or a database tag missing from the file both refuse the run.
		var mismatchSql = $"""
			SELECT to_char(d.date, 'YYYY-MM-DD')
			FROM (SELECT DISTINCT date FROM {Stage}) d
			WHERE EXISTS (SELECT 1 FROM {Name} t WHERE t.date = d.date)
				AND (
					EXISTS (SELECT 1 FROM {Stage} s WHERE s.date = d.date AND NOT EXISTS (SELECT 1 FROM {Name} t WHERE t.date = s.date AND t.tag = s.tag))
					OR EXISTS (SELECT 1 FROM {Name} t WHERE t.date = d.date AND NOT EXISTS (SELECT 1 FROM {Stage} s WHERE s.date = t.date AND s.tag = t.tag))
				)
			ORDER BY d.date
			""";
		await using var command = new NpgsqlCommand(mismatchSql, connection);
		await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
		if (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
		{
			var date = DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture);
			throw new ArchiveInvalidException($"{layout.Display(layout.DayTagPath(date))} differs from the tags the database holds for that date; the database was changed after this archive was written, so run make db-sync first.");
		}
	}

	private static async Task StageFileAsync(NpgsqlConnection connection, string display, DayTagFile file, CancellationToken cancellationToken)
	{
		using var document = await SettingsJson.ReadAsync(file.Path, display, FileKeys, cancellationToken).ConfigureAwait(false);
		var tagsElement = document.RootElement.GetProperty("tags");
		if (tagsElement.ValueKind != JsonValueKind.Array)
		{
			throw new ArchiveInvalidException($"{display} holds a tags field that is not a JSON array.");
		}

		if (tagsElement.GetArrayLength() == 0)
		{
			throw new ArchiveInvalidException($"{display} holds an empty tags array.");
		}

		var tags = new List<string>(tagsElement.GetArrayLength());
		var seen = new HashSet<string>(StringComparer.Ordinal);
		foreach (var element in tagsElement.EnumerateArray())
		{
			if (element.ValueKind != JsonValueKind.String)
			{
				throw new ArchiveInvalidException($"{display} holds a tag that is not text.");
			}

			var tag = element.GetString()!;
			if (!seen.Add(tag))
			{
				throw new ArchiveInvalidException($"{display} holds the duplicate tag '{tag}'.");
			}

			tags.Add(tag);
		}

		foreach (var tag in tags)
		{
			await using var command = new NpgsqlCommand($"INSERT INTO {Stage} (date, tag) VALUES (@date, @tag)", connection);
			command.Parameters.Add(new NpgsqlParameter("date", NpgsqlDbType.Date) { Value = file.Date });
			command.Parameters.Add(new NpgsqlParameter("tag", NpgsqlDbType.Text) { Value = tag });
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
}
