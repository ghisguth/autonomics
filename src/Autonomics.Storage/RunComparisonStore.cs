using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Analytics.Runs;

using Microsoft.EntityFrameworkCore;

namespace Autonomics.Storage;

/// <summary>EF Core implementation of <see cref="IRunComparisonStore"/>: read-only and untracked; the activity name is selected only to match the route rules on read and never leaves the comparison.</summary>
public sealed class RunComparisonStore : IRunComparisonStore
{
	private readonly IDbContextFactory<AutonomicsDbContext> _contextFactory;

	/// <summary>Initializes a new instance of the <see cref="RunComparisonStore"/> class.</summary>
	/// <param name="contextFactory">Creates contexts over the shared data source.</param>
	public RunComparisonStore(IDbContextFactory<AutonomicsDbContext> contextFactory)
	{
		_contextFactory = contextFactory;
	}

	/// <inheritdoc />
	public async Task<IReadOnlyList<RunFacts>> GetRunsAsync(DateOnly firstDay, DateOnly lastDay, CancellationToken cancellationToken)
	{
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		return await context.Activities.AsNoTracking()
			.Where(e => e.WorkoutType != null && e.Date >= firstDay && e.Date <= lastDay)
			.OrderBy(e => e.StartTimeLocal)
			.ThenBy(e => e.ActivityId)
			.Select(e => new RunFacts
			{
				ActivityId = e.ActivityId,
				StartTimeLocal = e.StartTimeLocal,
				Date = e.Date,
				TypeKey = e.TypeKey,
				WorkoutType = e.WorkoutType,
				WorkoutRule = e.WorkoutRule,
				Name = e.Name,
				HrSource = e.HrSource,
				DistanceM = e.DistanceM,
				DurationS = e.DurationS,
				MovingS = e.MovingS,
				AvgSpeedMps = e.AvgSpeedMps,
				Fastest1kS = e.Fastest1kS,
				Fastest5kS = e.Fastest5kS,
				ElevationGainM = e.ElevationGainM,
				AvgHrBpm = e.AvgHrBpm,
				MaxHrBpm = e.MaxHrBpm,
				Z4S = e.Z4S,
				AvgRespiration = e.AvgRespiration,
				AvgPowerW = e.AvgPowerW,
				WPerBpm = e.WPerBpm,
				DecouplingPercent = e.DecouplingPercent,
				TrainingLoad = e.TrainingLoad,
				CadenceLockExcludedS = e.CadenceLockExcludedS,
			})
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);
	}
}
