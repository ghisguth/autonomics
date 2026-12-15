using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Analytics;
using Autonomics.Models;
using Autonomics.Storage;

using Microsoft.EntityFrameworkCore;

namespace Autonomics.ReadModels;

/// <summary>Computes the goal and cut tracker verdict on read from <c>body_measurements</c> and the stored targets (docs/architecture/ANALYTICS.md §11).</summary>
public sealed class BodyGoalService
{
	private readonly IDbContextFactory<AutonomicsDbContext> _contextFactory;
	private readonly ISettingsStore _settingsStore;

	/// <summary>Initializes a new instance of the <see cref="BodyGoalService"/> class.</summary>
	/// <param name="contextFactory">Creates contexts over the shared data source.</param>
	/// <param name="settingsStore">The settings store.</param>
	public BodyGoalService(IDbContextFactory<AutonomicsDbContext> contextFactory, ISettingsStore settingsStore)
	{
		_contextFactory = contextFactory;
		_settingsStore = settingsStore;
	}

	/// <summary>Returns the verdict as of <paramref name="date"/>, over every scale reading up to that date.</summary>
	/// <param name="date">The date the verdict is as of.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The verdict.</returns>
	public async Task<BodyGoalDto> GetAsync(DateOnly date, CancellationToken cancellationToken)
	{
		var targets = (await _settingsStore.GetAsync(cancellationToken).ConfigureAwait(false)).Targets;
		var scaleKind = WireValues.ToText(FitIndexKind.Scale);
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var readings = await context.BodyMeasurements.AsNoTracking()
			.Where(e => e.Kind == scaleKind && e.WeightKg != null && e.Date <= date)
			.Select(e => new BodyGoalReading { MeasuredLocal = e.MeasuredLocal, WeightKg = e.WeightKg!.Value, FatFreeKg = e.FatFreeKg })
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);
		return BodyGoal.Evaluate(date, readings, targets);
	}
}
