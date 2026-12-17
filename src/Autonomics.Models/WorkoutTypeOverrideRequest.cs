namespace Autonomics.Models;

/// <summary>The body of <c>PUT /api/activities/{activityId}/workout-type</c>: the run's new manual workout type, or <see langword="null"/> to clear the override.</summary>
public sealed class WorkoutTypeOverrideRequest
{
	/// <summary>Gets the new workout type; the property is <c>required</c>, so a body without <c>workoutType</c> fails binding with <c>400</c> while an explicit <c>null</c> clears the override.</summary>
	public required WorkoutType? WorkoutType { get; init; }
}
