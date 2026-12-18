using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Analytics.Strength;

using Microsoft.EntityFrameworkCore;

namespace Autonomics.Storage;

/// <summary>EF Core implementation of <see cref="IStrengthStore"/>: read-only and untracked. The type key filter is only a coarse cut; <see cref="StrengthProgression"/> decides the kind.</summary>
public sealed class StrengthStore : IStrengthStore
{
	private readonly IDbContextFactory<AutonomicsDbContext> _contextFactory;

	/// <summary>Initializes a new instance of the <see cref="StrengthStore"/> class.</summary>
	/// <param name="contextFactory">Creates contexts over the shared data source.</param>
	public StrengthStore(IDbContextFactory<AutonomicsDbContext> contextFactory)
	{
		_contextFactory = contextFactory;
	}

	/// <inheritdoc />
	public async Task<IReadOnlyList<StrengthSessionFacts>> GetSessionsAsync(DateOnly firstDay, DateOnly lastDay, CancellationToken cancellationToken)
	{
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var activities = context.Activities.AsNoTracking()
			.Where(e => e.TypeKey != null && e.TypeKey.Contains("strength") && e.WorkoutType == null && e.Date >= firstDay && e.Date <= lastDay);
		var sessions = await activities
			.OrderBy(e => e.StartTimeLocal)
			.ThenBy(e => e.ActivityId)
			.Select(e => new { e.ActivityId, e.StartTimeLocal, e.Date, e.TypeKey, e.WorkoutType, e.Name, e.DurationS, e.MovingS, e.AvgHrBpm, e.MaxHrBpm, e.AnaerobicTe, e.TrainingLoad, e.FitSha256 })
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);
		var entries = await context.StrengthSets.AsNoTracking()
			.Join(activities, s => s.ActivityId, a => a.ActivityId, (s, _) => s)
			.OrderBy(s => s.ActivityId)
			.ThenBy(s => s.Ordinal)
			.Select(s => new { s.ActivityId, Facts = new StrengthSetFacts { Category = s.Category, Exercise = s.Exercise, Sets = s.Sets, Reps = s.Reps, MaxWeightKg = s.MaxWeightKg, VolumeKg = s.VolumeKg } })
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);
		var byActivity = entries.ToLookup(e => e.ActivityId, e => e.Facts);
		return [.. sessions.Select(a => new StrengthSessionFacts
		{
			ActivityId = a.ActivityId,
			StartTimeLocal = a.StartTimeLocal,
			Date = a.Date,
			TypeKey = a.TypeKey,
			WorkoutType = a.WorkoutType,
			FitSha256 = a.FitSha256,
			Name = a.Name,
			DurationS = a.DurationS,
			MovingS = a.MovingS,
			AvgHrBpm = a.AvgHrBpm,
			MaxHrBpm = a.MaxHrBpm,
			AnaerobicTe = a.AnaerobicTe,
			TrainingLoad = a.TrainingLoad,
			Sets = [.. byActivity[a.ActivityId]],
		})];
	}
}
