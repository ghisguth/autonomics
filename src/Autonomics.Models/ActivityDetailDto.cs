using System.Collections.Generic;

namespace Autonomics.Models;

/// <summary>One activity with everything the detail route serves: the list entry, the matched rule, the zone profile and the zones, and for a strength session the per-set breakdown (<c>GET /api/activities/{activityId}</c>).</summary>
public sealed class ActivityDetailDto
{
	/// <summary>Gets the activity as the list serves it.</summary>
	public required ActivityDto Activity { get; init; }

	/// <summary>Gets the name of the rule that gave the workout type; <see langword="null"/> when none matched.</summary>
	public string? WorkoutRule { get; init; }

	/// <summary>Gets whether the workout type comes from a manual override (<c>activity_workout_overrides</c>) rather than the automatic classification.</summary>
	public required bool WorkoutTypeOverridden { get; init; }

	/// <summary>Gets the zone profile the zone seconds were computed against, as the settings serve it; <see langword="null"/> without one.</summary>
	public HrZoneProfileDto? ZoneProfile { get; init; }

	/// <summary>Gets the five zones against that profile; empty when the profile is missing or there are no zone seconds.</summary>
	public required IReadOnlyList<ActivityZoneDto> Zones { get; init; }

	/// <summary>Gets the working sets per exercise of a strength session; <see langword="null"/> for any other kind or without a FIT file.</summary>
	public IReadOnlyList<ActivityStrengthExerciseDto>? StrengthExercises { get; init; }
}
