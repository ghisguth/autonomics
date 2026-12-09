using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Analytics.Runs;

namespace Autonomics.Storage;

/// <summary>Reads the projected runs (<c>activities</c> rows with a <c>workout_type</c>) the like-for-like comparisons group.</summary>
public interface IRunComparisonStore
{
	/// <summary>Returns the runs of an inclusive range.</summary>
	/// <param name="firstDay">The first day.</param>
	/// <param name="lastDay">The last day.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The runs, oldest first.</returns>
	Task<IReadOnlyList<RunFacts>> GetRunsAsync(DateOnly firstDay, DateOnly lastDay, CancellationToken cancellationToken);
}
