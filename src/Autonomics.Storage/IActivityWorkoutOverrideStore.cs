using System.Threading;
using System.Threading.Tasks;

using Autonomics.Models;

namespace Autonomics.Storage;

/// <summary>Writes the manual workout-type overrides (<c>activity_workout_overrides</c>); no projection or reprocess deletes the table, so an override survives a reprocess.</summary>
public interface IActivityWorkoutOverrideStore
{
	/// <summary>Sets the activity's override, replacing any earlier one.</summary>
	/// <param name="activityId">The Garmin activity id.</param>
	/// <param name="workoutType">The manual workout type.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>A task that completes when the row is stored.</returns>
	Task SetAsync(long activityId, WorkoutType workoutType, CancellationToken cancellationToken);

	/// <summary>Clears the activity's override; an activity without one is left alone.</summary>
	/// <param name="activityId">The Garmin activity id.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>A task that completes when the row is gone.</returns>
	Task DeleteAsync(long activityId, CancellationToken cancellationToken);
}
