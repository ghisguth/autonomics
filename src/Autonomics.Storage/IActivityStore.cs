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
}
