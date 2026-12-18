using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Analytics;
using Autonomics.Models;
using Autonomics.Storage;

using Microsoft.EntityFrameworkCore;

namespace Autonomics.ReadModels;

/// <summary>Computes the Readiness Throttle on read from <c>daily_wellness</c> and the stored throttle settings (docs/architecture/ANALYTICS.md §8).</summary>
public sealed class ThrottleService
{
	private readonly IDbContextFactory<AutonomicsDbContext> _contextFactory;
	private readonly ISettingsStore _settingsStore;
	private readonly IDayTagStore _dayTags;

	/// <summary>Initializes a new instance of the <see cref="ThrottleService"/> class.</summary>
	/// <param name="contextFactory">Creates contexts over the shared data source.</param>
	/// <param name="settingsStore">The settings store.</param>
	/// <param name="dayTags">The day-tag store, read when the settings exclude a tag.</param>
	public ThrottleService(IDbContextFactory<AutonomicsDbContext> contextFactory, ISettingsStore settingsStore, IDayTagStore dayTags)
	{
		_contextFactory = contextFactory;
		_settingsStore = settingsStore;
		_dayTags = dayTags;
	}

	/// <summary>Returns the throttle of every day of an inclusive range, from one read of the settings and one of the wellness rows.</summary>
	/// <param name="from">The first day.</param>
	/// <param name="to">The last day, not before <paramref name="from"/>.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>One entry per day, ascending.</returns>
	public async Task<IReadOnlyList<ThrottleDayDto>> GetAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
	{
		var allSettings = await _settingsStore.GetAsync(cancellationToken).ConfigureAwait(false);
		var settings = allSettings.Throttle;

		// The first day's baseline window ends baselineGapDays days before it and spans baselineDays, so the read reaches back
		// baselineDays + baselineGapDays; the previous-day readiness average ends a day earlier still inside it, and baselineDays
		// (at least 7) covers the 7-night maximum of shortSleepNights. The HRV-falling rule compares the average of HrvAverageDays
		// ending HrvFallingDays before the judged day, which reaches back hrvFallingDays + hrvAverageDays - 1 and can exceed the
		// baseline reach when the baseline is short. The day tags are read over the same first..to range, and only when the settings
		// exclude a tag, so the default costs no query.
		var lookback = Math.Max(settings.BaselineDays + settings.BaselineGapDays, settings.HrvFallingDays + settings.HrvAverageDays - 1);
		var first = from.AddDays(-lookback);
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var days = await context.DailyWellness.AsNoTracking()
			.Where(e => e.Date >= first && e.Date <= to)
			.Select(e => new ThrottleDay(e.Date, e.HrvLastNightMs, e.HrvStatus, e.SleepScore, e.ReadinessScore, e.SleepS))
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);
		var dayTags = settings.BaselineExcludedTags.Count == 0 ? [] : await _dayTags.GetAsync(first, to, cancellationToken).ConfigureAwait(false);
		return new ReadinessThrottle(settings, allSettings.TrainingCalendar).Evaluate(days, dayTags, from, to);
	}
}
