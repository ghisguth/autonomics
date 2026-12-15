using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Autonomics.Storage;

/// <summary>Writes the Garmin raw landing tables for the sync (docs/architecture/DATA-MODEL.md §2): one place owns the <c>source</c> value and the conflict rule: a mock sync updates only rows that are themselves mock.</summary>
public interface IGarminRawStore
{
	/// <summary>Gets the newest <c>garmin_daily_raw.date</c>.</summary>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The day, or <see langword="null"/> when the table is empty.</returns>
	Task<DateOnly?> GetNewestDailyDateAsync(CancellationToken cancellationToken);

	/// <summary>Gets the oldest <c>garmin_daily_raw.date</c>.</summary>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The day, or <see langword="null"/> when the table is empty.</returns>
	Task<DateOnly?> GetOldestDailyDateAsync(CancellationToken cancellationToken);

	/// <summary>Inserts or replaces one daily payload and bumps its <c>fetched_at</c>.</summary>
	/// <param name="day">The day.</param>
	/// <param name="endpoint">The daily key.</param>
	/// <param name="payload">The JSON text, verbatim.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns><see langword="true"/> when a row was written; <see langword="false"/> when the guard of a mock sync left an archive or sync row alone.</returns>
	Task<bool> UpsertDailyAsync(DateOnly day, string endpoint, string payload, CancellationToken cancellationToken);

	/// <summary>Inserts or replaces one profile snapshot and bumps its <c>fetched_at</c>.</summary>
	/// <param name="kind">The profile kind.</param>
	/// <param name="payload">The JSON text, verbatim.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns><see langword="true"/> when a row was written; <see langword="false"/> when the guard of a mock sync left an archive or sync row alone.</returns>
	Task<bool> UpsertProfileAsync(string kind, string payload, CancellationToken cancellationToken);

	/// <summary>Tells whether any activity row exists.</summary>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns><see langword="true"/> when the table is not empty.</returns>
	Task<bool> AnyActivityAsync(CancellationToken cancellationToken);

	/// <summary>Picks the ids that already have a raw row.</summary>
	/// <param name="activityIds">The ids to look up.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The known ids among them.</returns>
	Task<IReadOnlySet<long>> GetKnownActivityIdsAsync(IReadOnlyCollection<long> activityIds, CancellationToken cancellationToken);

	/// <summary>Inserts an activity row; an existing row is never touched, so its <c>fit_sha256</c> never changes.</summary>
	/// <param name="activityId">The activity id.</param>
	/// <param name="meta">The summary JSON, verbatim.</param>
	/// <param name="fitSha256">The sha256 of the stored zip, or <see langword="null"/> when Garmin had no file.</param>
	/// <param name="startTimeLocal">The local start time.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns><see langword="true"/> when the row was inserted, <see langword="false"/> when it already existed.</returns>
	Task<bool> InsertActivityAsync(long activityId, string meta, string? fitSha256, DateTime startTimeLocal, CancellationToken cancellationToken);

	/// <summary>Replaces the summary of a known activity when it differs (JSON equality, not text) and bumps its <c>fetched_at</c>; the FIT hash stays.</summary>
	/// <param name="activityId">The activity id.</param>
	/// <param name="meta">The summary JSON, verbatim.</param>
	/// <param name="startTimeLocal">The local start time of the new summary.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The local start time the row had before, or <see langword="null"/> when nothing changed.</returns>
	Task<DateTime?> UpdateActivityMetaAsync(long activityId, string meta, DateTime startTimeLocal, CancellationToken cancellationToken);
}
