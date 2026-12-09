using System.Collections.Generic;

namespace Autonomics.Models;

/// <summary>
/// One ordered run-classification rule (docs/architecture/ANALYTICS.md §4). Every predicate is optional; a rule matches an
/// activity when all the predicates it sets hold.
/// </summary>
public sealed class RunClassificationRule
{
	/// <summary>Gets the rule name, unique within the list.</summary>
	public required string Name { get; init; }

	/// <summary>Gets the type an activity gets when the rule matches.</summary>
	public required WorkoutType WorkoutType { get; init; }

	/// <summary>Gets the Garmin activity type keys the rule applies to; empty means any.</summary>
	public IReadOnlyList<string> TypeKeys { get; init; } = [];

	/// <summary>Gets the minimum distance in metres.</summary>
	public double? MinDistanceM { get; init; }

	/// <summary>Gets the maximum distance in metres.</summary>
	public double? MaxDistanceM { get; init; }

	/// <summary>Gets the minimum duration in seconds.</summary>
	public double? MinDurationS { get; init; }

	/// <summary>Gets the maximum duration in seconds.</summary>
	public double? MaxDurationS { get; init; }

	/// <summary>Gets the minimum elevation gain in metres per kilometre.</summary>
	public double? MinElevationGainMPerKm { get; init; }

	/// <summary>Gets the maximum elevation gain in metres per kilometre.</summary>
	public double? MaxElevationGainMPerKm { get; init; }

	/// <summary>Gets the HR zone (1 to 5) the activity must have spent time in; needs <see cref="MinZoneS"/>.</summary>
	public int? Zone { get; init; }

	/// <summary>Gets the seconds the activity must have spent in <see cref="Zone"/>.</summary>
	public int? MinZoneS { get; init; }

	/// <summary>Gets whether the activity must (true) or must not (false) be a structured workout.</summary>
	public bool? StructuredWorkout { get; init; }

	/// <summary>Gets a regular expression the activity name must match.</summary>
	public string? NamePattern { get; init; }
}
