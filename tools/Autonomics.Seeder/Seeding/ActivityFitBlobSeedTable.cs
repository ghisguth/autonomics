using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Console;
using Autonomics.Seeder.Data;

using Npgsql;

using NpgsqlTypes;

namespace Autonomics.Seeder.Seeding;

/// <summary>
/// <c>activity_fit_blobs</c>: one row per <c>garmin/activities/&lt;id&gt;.zip</c>, the zip bytes verbatim with their
/// sha256 (the same hash <c>garmin_activity_raw.fit_sha256</c> holds), tagged <c>source = 'archive'</c>. A row is rewritten only when its bytes differ or it is a
/// <c>mock</c> row (retagged even when the bytes are equal); a <c>sync</c> row is never touched and counts as kept when the bytes differ. Then <c>created_at</c> moves to this run's instant: it
/// records when the current bytes were stored. A zip whose
/// file left the archive keeps its row. Bytes are stored without opening the zip.
/// </summary>
internal sealed class ActivityFitBlobSeedTable : ISeedTable
{
	private const string Stage = "stage_activity_fit_blobs";
	private static readonly string[] Keys = ["activity_id"];
	private static readonly string[] Compare = ["sha256", "zip_bytes"];

	/// <inheritdoc />
	public string Name => "activity_fit_blobs";

	/// <inheritdoc />
	public string CountSql => $"SELECT count(*) FROM {Name}";

	/// <inheritdoc />
	public string StagingSql => $"CREATE TEMP TABLE {Stage} (activity_id bigint, sha256 text, zip_bytes bytea, source text NOT NULL DEFAULT 'archive') ON COMMIT DROP";

	/// <inheritdoc />
	public string ClassifySql => SeedSql.Classify(Name, Stage, Keys, Compare, "t.source = 'sync'", "t.source = 'mock'");

	/// <inheritdoc />
	public string MergeSql =>
		$"INSERT INTO {Name} AS t (activity_id, sha256, zip_bytes, created_at, source) SELECT activity_id, sha256, zip_bytes, @now, source FROM {Stage} "
		+ "ON CONFLICT (activity_id) DO UPDATE SET sha256 = excluded.sha256, zip_bytes = excluded.zip_bytes, created_at = excluded.created_at, source = excluded.source "
		+ "WHERE t.source <> 'sync' AND ((t.sha256, t.zip_bytes) IS DISTINCT FROM (excluded.sha256, excluded.zip_bytes) OR t.source = 'mock')";

	/// <inheritdoc />
	public int Total(ArchiveListing listing) => listing.Zips.Count;

	/// <inheritdoc />
	public string? Note(ArchiveListing listing)
	{
		var withSummary = listing.Activities.Select(a => a.Id).ToHashSet();
		var orphans = listing.Zips.Count(z => ArchiveLayout.TryParseActivityZipName(Path.GetFileName(z), out var id) && !withSummary.Contains(id));
		return orphans == 0 ? null : $"{Format.Count(orphans)} zips have no <id>_meta.json: their blobs are loaded, no activity row exists for them.";
	}

	/// <inheritdoc />
	public async Task StageAsync(NpgsqlConnection connection, ArchiveLayout layout, ArchiveListing listing, ProgressScope progress, CancellationToken cancellationToken)
	{
		var zips = new List<(string Path, long Id)>();
		var offenders = new List<string>();
		foreach (var path in listing.Zips)
		{
			if (ArchiveLayout.TryParseActivityZipName(Path.GetFileName(path), out var id) && new FileInfo(path).Length > 0)
			{
				zips.Add((path, id));
			}
			else
			{
				offenders.Add(path);
			}
		}

		await using var writer = await connection.BeginBinaryImportAsync($"COPY {Stage} (activity_id, sha256, zip_bytes) FROM STDIN (FORMAT BINARY)", cancellationToken).ConfigureAwait(false);
		writer.Timeout = TimeSpan.FromMinutes(10);
		var seen = new Dictionary<string, string>(StringComparer.Ordinal);
		foreach (var (path, id) in zips)
		{
			// One file at a time: the archive is over 100 MB, a single zip about 1 MB.
			var bytes = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
			var sha = Sha256Hex.Of(bytes);
			if (seen.TryGetValue(sha, out var first))
			{
				offenders.Add(path);
				if (!offenders.Contains(first))
				{
					offenders.Add(first);
				}
			}
			else
			{
				seen.Add(sha, path);
			}

			await writer.StartRowAsync(cancellationToken).ConfigureAwait(false);
			await writer.WriteAsync(id, NpgsqlDbType.Bigint, cancellationToken).ConfigureAwait(false);
			await writer.WriteAsync(sha, NpgsqlDbType.Text, cancellationToken).ConfigureAwait(false);
			await writer.WriteAsync(bytes, NpgsqlDbType.Bytea, cancellationToken).ConfigureAwait(false);
			progress.Advance();
		}

		ThrowIfAny(layout, offenders);
		await writer.CompleteAsync(cancellationToken).ConfigureAwait(false);
	}

	private static void ThrowIfAny(ArchiveLayout layout, List<string> offenders)
	{
		if (offenders.Count == 0)
		{
			return;
		}

		var paths = offenders.Select(layout.Display).Order(StringComparer.Ordinal);
		throw new ArchiveInvalidException($"{Format.Count(offenders.Count)} zip(s) cannot be loaded (a name other than <id>.zip, no bytes, or the same bytes as another zip): {string.Join("; ", paths)}.");
	}
}
