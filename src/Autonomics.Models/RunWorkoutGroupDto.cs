using System.Collections.Generic;

namespace Autonomics.Models;

/// <summary>The runs of one workout type in a range, with the first-to-latest comparison.</summary>
public sealed class RunWorkoutGroupDto
{
	/// <summary>Gets the workout type.</summary>
	public required WorkoutType WorkoutType { get; init; }

	/// <summary>Gets the display name of the long-run route the group compares; <see langword="null"/> when no route rule matched or the type has no routes.</summary>
	public string? Route { get; init; }

	/// <summary>Gets what the verdict is judged on: the peak for hard types, the steady state for the rest.</summary>
	public required RunComparisonBasis Basis { get; init; }

	/// <summary>Gets the sessions, oldest first (start time, then activity id).</summary>
	public required IReadOnlyList<RunComparisonSessionDto> Sessions { get; init; }

	/// <summary>Gets the change from the first to the latest sessions; <see langword="null"/> for a single session.</summary>
	public RunComparisonDeltaDto? Deltas { get; init; }

	/// <summary>Gets the verdict.</summary>
	public required RunComparisonVerdict Verdict { get; init; }

	/// <summary>Gets a one-line summary of the deltas that carry the verdict; <see langword="null"/> without a verdict.</summary>
	public string? VerdictSummary { get; init; }
}
