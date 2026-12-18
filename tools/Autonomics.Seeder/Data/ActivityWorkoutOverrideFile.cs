namespace Autonomics.Seeder.Data;

/// <summary>An activity workout-type override file (<c>settings/activity_workout_overrides/&lt;activity_id&gt;.json</c>).</summary>
/// <param name="ActivityId">The Garmin activity id, from the file name.</param>
/// <param name="Path">The file.</param>
public sealed record ActivityWorkoutOverrideFile(long ActivityId, string Path);
