using System.Collections.Generic;

namespace Autonomics.Analytics.Projections;

/// <summary>What the run-classification rules can see of one activity.</summary>
public sealed record RunFacts
{
	/// <summary>Gets whether the activity is a run (Garmin type key <c>running</c> or a child of parent type 1).</summary>
	public required bool IsRun { get; init; }

	/// <summary>Gets the Garmin activity type key.</summary>
	public string? TypeKey { get; init; }

	/// <summary>Gets whether the FIT session is a treadmill; foot-pod pace never counts as cadence lock and the run leaves the outdoor comparisons.</summary>
	public bool IsTreadmill { get; init; }

	/// <summary>Gets the activity name.</summary>
	public string? Name { get; init; }

	/// <summary>Gets the distance in meters.</summary>
	public decimal? DistanceM { get; init; }

	/// <summary>Gets the timer duration in seconds.</summary>
	public decimal? DurationS { get; init; }

	/// <summary>Gets the elevation gain in meters.</summary>
	public decimal? ElevationGainM { get; init; }

	/// <summary>Gets the seconds in zones 1 to 5, or <see langword="null"/> without a FIT file; a zone without a profile is <see langword="null"/>.</summary>
	public IReadOnlyList<int?>? Zones { get; init; }

	/// <summary>Gets whether the raw meta carries a <c>workoutId</c>.</summary>
	public required bool StructuredWorkout { get; init; }
}
