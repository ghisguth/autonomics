using System.Collections.Generic;

using Autonomics.Models;

namespace Autonomics.Analytics.Activities;

/// <summary>Everything the activity detail reads: the stored activity, the zone profile it points at and, for a strength session, the FIT sets.</summary>
public sealed class ActivityDetailFacts
{
	/// <summary>Gets the stored activity facts; the activity name is never part of it.</summary>
	public required ActivityFacts Facts { get; init; }

	/// <summary>Gets the name of the rule that gave the workout type, or <see langword="null"/> when none matched.</summary>
	public string? WorkoutRule { get; init; }

	/// <summary>Gets whether the workout type comes from a manual override rather than the automatic classification.</summary>
	public bool WorkoutTypeOverridden { get; init; }

	/// <summary>Gets the zone profile the zone seconds were computed against, or <see langword="null"/> without one.</summary>
	public HrZoneProfileDto? ZoneProfile { get; init; }

	/// <summary>Gets the FIT sets of a strength session, or <see langword="null"/> without a stored file or when it holds no FIT file.</summary>
	public IReadOnlyList<FitSetFacts>? FitSets { get; init; }
}
