using System;

namespace Autonomics.Storage.Entities;

/// <summary>A row of <c>activity_workout_overrides</c>: one user-entered manual workout type of one activity (docs/architecture/DATA-MODEL.md §5).</summary>
public sealed class ActivityWorkoutOverrideEntity
{
	/// <summary>Gets or sets the Garmin activity id (the key; no FK to <c>activities</c>, which reprocess rebuilds).</summary>
	public long ActivityId { get; set; }

	/// <summary>Gets or sets the workout type's stored text, one of the migration's CHECK values.</summary>
	public required string WorkoutType { get; set; }

	/// <summary>Gets or sets when the override was last saved.</summary>
	public DateTimeOffset UpdatedAt { get; set; }
}
