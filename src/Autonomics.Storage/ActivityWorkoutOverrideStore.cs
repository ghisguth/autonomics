using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Models;

using Microsoft.EntityFrameworkCore;

namespace Autonomics.Storage;

/// <summary>EF Core implementation of <see cref="IActivityWorkoutOverrideStore"/>: the overrides are user input, so only this store and the API write them, and no reprocess deletes them.</summary>
public sealed class ActivityWorkoutOverrideStore : IActivityWorkoutOverrideStore
{
	private readonly IDbContextFactory<AutonomicsDbContext> _contextFactory;
	private readonly TimeProvider _timeProvider;

	/// <summary>Initializes a new instance of the <see cref="ActivityWorkoutOverrideStore"/> class.</summary>
	/// <param name="contextFactory">Creates contexts over the shared data source.</param>
	/// <param name="timeProvider">The clock that stamps <c>updated_at</c>.</param>
	public ActivityWorkoutOverrideStore(IDbContextFactory<AutonomicsDbContext> contextFactory, TimeProvider timeProvider)
	{
		_contextFactory = contextFactory;
		_timeProvider = timeProvider;
	}

	/// <inheritdoc />
	public async Task SetAsync(long activityId, WorkoutType workoutType, CancellationToken cancellationToken)
	{
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var entity = await context.ActivityWorkoutOverrides.FindAsync([activityId], cancellationToken).ConfigureAwait(false);
		if (entity is null)
		{
			context.ActivityWorkoutOverrides.Add(new Entities.ActivityWorkoutOverrideEntity { ActivityId = activityId, WorkoutType = WireValues.ToText(workoutType), UpdatedAt = _timeProvider.GetUtcNow() });
		}
		else
		{
			entity.WorkoutType = WireValues.ToText(workoutType);
			entity.UpdatedAt = _timeProvider.GetUtcNow();
		}

		await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
	}

	/// <inheritdoc />
	public async Task DeleteAsync(long activityId, CancellationToken cancellationToken)
	{
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		await context.ActivityWorkoutOverrides.Where(e => e.ActivityId == activityId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
	}
}
