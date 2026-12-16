using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Analytics.Activities;

namespace Autonomics.Storage;

/// <summary>Reads every projected activity (<c>activities</c> rows, and the <c>strength_sets</c> of strength sessions) of a range for the activity list.</summary>
public interface IActivityStore
{
	/// <summary>Returns the activities of an inclusive range; the activity name is never read.</summary>
	/// <param name="firstDay">The first day.</param>
	/// <param name="lastDay">The last day.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The activities, oldest first, strength sessions with all their exercise entries.</returns>
	Task<IReadOnlyList<ActivityFacts>> GetActivitiesAsync(DateOnly firstDay, DateOnly lastDay, CancellationToken cancellationToken);

	/// <summary>Returns one activity with the rule it matched, the zone profile it points at, the FIT hash and — for a strength session — its exercise entries; the activity name is never read.</summary>
	/// <param name="activityId">The Garmin activity id.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The stored activity, or <see langword="null"/> when no row has that id.</returns>
	Task<StoredActivity?> GetActivityAsync(long activityId, CancellationToken cancellationToken);

	/// <summary>Returns the stored FIT zip of an activity.</summary>
	/// <param name="activityId">The Garmin activity id.</param>
	/// <param name="sha256">The hash the activity row stores.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The zip bytes, or <see langword="null"/> without a blob factory, without a blob, or on a hash mismatch.</returns>
	Task<byte[]?> GetFitZipAsync(long activityId, string sha256, CancellationToken cancellationToken);
}
