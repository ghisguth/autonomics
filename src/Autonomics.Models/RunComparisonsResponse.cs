using System;
using System.Collections.Generic;

namespace Autonomics.Models;

/// <summary>The like-for-like run tables of a range (<c>GET /api/runs/comparisons</c>), one group per workout type that has a run in it.</summary>
public sealed class RunComparisonsResponse
{
	/// <summary>Gets the first day of the range.</summary>
	public required DateOnly From { get; init; }

	/// <summary>Gets the last day of the range (inclusive).</summary>
	public required DateOnly To { get; init; }

	/// <summary>Gets the runs of the range, every group together.</summary>
	public required int TotalRuns { get; init; }

	/// <summary>Gets the groups in <see cref="WorkoutType"/> declaration order; a type without a run in the range is left out.</summary>
	public required IReadOnlyList<RunWorkoutGroupDto> Groups { get; init; }
}
