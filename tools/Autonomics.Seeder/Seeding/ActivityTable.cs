using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Console;
using Autonomics.Seeder.Data;

using Npgsql;

using NpgsqlTypes;

namespace Autonomics.Seeder.Seeding;

/// <summary>
/// <c>garmin_activity_raw</c>: one row per activity, the summary verbatim. <c>fit_sha256</c> is the sha256 of the
/// original zip next to it (null without one); a changed zip under an unchanged summary still updates the row, so the
/// hash is never stale.
/// </summary>
internal sealed class ActivityTable : RawTable
{
	/// <summary>Initializes a new instance of the <see cref="ActivityTable"/> class.</summary>
	public ActivityTable()
		: base(
			"garmin_activity_raw",
			"activity_id bigint, meta jsonb, fit_sha256 text, start_time_local timestamp",
			["activity_id"],
			["meta", "fit_sha256", "start_time_local"],
			["meta", "fit_sha256"])
	{
	}

	/// <inheritdoc />
	public override int Total(ArchiveListing listing) => listing.Activities.Count;

	/// <inheritdoc />
	public override async Task StageAsync(NpgsqlConnection connection, ArchiveLayout layout, ArchiveListing listing, ProgressScope progress, CancellationToken cancellationToken)
	{
		await using var writer = await connection.BeginBinaryImportAsync($"COPY {Stage} (activity_id, meta, fit_sha256, start_time_local) FROM STDIN (FORMAT BINARY)", cancellationToken).ConfigureAwait(false);
		foreach (var file in listing.Activities)
		{
			var display = layout.Display(file.MetaPath);
			var meta = await JsonPayload.ReadAsync(file.MetaPath, display, cancellationToken).ConfigureAwait(false);
			var startTime = ReadStartTime(meta, file.Id, display);
			var sha = file.ZipPath is null ? null : await Sha256Hex.OfFileAsync(file.ZipPath, cancellationToken).ConfigureAwait(false);

			await writer.StartRowAsync(cancellationToken).ConfigureAwait(false);
			await writer.WriteAsync(file.Id, NpgsqlDbType.Bigint, cancellationToken).ConfigureAwait(false);
			await writer.WriteAsync(meta, NpgsqlDbType.Jsonb, cancellationToken).ConfigureAwait(false);
			await writer.WriteAsync(sha, NpgsqlDbType.Text, cancellationToken).ConfigureAwait(false);
			await writer.WriteAsync(startTime, NpgsqlDbType.Timestamp, cancellationToken).ConfigureAwait(false);
			progress.Advance();
		}

		await writer.CompleteAsync(cancellationToken).ConfigureAwait(false);
	}

	private static System.DateTime ReadStartTime(string meta, long id, string display)
	{
		using var document = JsonDocument.Parse(meta);
		var root = document.RootElement;
		if (root.ValueKind != JsonValueKind.Object
			|| !root.TryGetProperty("activityId", out var activityId)
			|| activityId.ValueKind != JsonValueKind.Number
			|| !activityId.TryGetInt64(out var found)
			|| found != id)
		{
			throw new ArchiveInvalidException($"{display} has no activityId equal to the id in its file name ({id}).");
		}

		if (!root.TryGetProperty("startTimeLocal", out var start)
			|| start.ValueKind != JsonValueKind.String
			|| !ArchiveLayout.TryParseStartTime(start.GetString(), out var startTime))
		{
			throw new ArchiveInvalidException($"{display} has no startTimeLocal of the form yyyy-MM-dd HH:mm:ss.");
		}

		return startTime;
	}
}
