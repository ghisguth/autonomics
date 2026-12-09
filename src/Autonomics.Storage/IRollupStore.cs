using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Analytics.Rollups;

namespace Autonomics.Storage;

/// <summary>Reads the projected rows the summary and weekly rollups aggregate (<c>daily_wellness</c>, <c>activities</c>, <c>body_measurements</c>).</summary>
public interface IRollupStore
{
	/// <summary>Returns the <c>daily_wellness</c> rows of an inclusive range.</summary>
	/// <param name="firstDay">The first day.</param>
	/// <param name="lastDay">The last day.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The rows, oldest first.</returns>
	Task<IReadOnlyList<WellnessDay>> GetWellnessAsync(DateOnly firstDay, DateOnly lastDay, CancellationToken cancellationToken);

	/// <summary>Returns the activities of an inclusive range.</summary>
	/// <param name="firstDay">The first day.</param>
	/// <param name="lastDay">The last day.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The activities, oldest first.</returns>
	Task<IReadOnlyList<ActivityFacts>> GetActivitiesAsync(DateOnly firstDay, DateOnly lastDay, CancellationToken cancellationToken);

	/// <summary>Returns the body readings of an inclusive range.</summary>
	/// <param name="firstDay">The first day.</param>
	/// <param name="lastDay">The last day.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The readings, oldest first.</returns>
	Task<IReadOnlyList<BodyReading>> GetBodyAsync(DateOnly firstDay, DateOnly lastDay, CancellationToken cancellationToken);
}
