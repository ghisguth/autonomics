using System;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Analytics.Activities;
using Autonomics.Analytics.Rollups;
using Autonomics.Analytics.Runs;
using Autonomics.Analytics.Strength;
using Autonomics.Storage;

namespace Autonomics.ReadModels;

/// <summary>Gathers the read model answers of one range for the Markdown export, with the same store calls and calculators as the read routes.</summary>
public sealed class ExportService
{
	private readonly IRollupStore _rollups;
	private readonly IWellnessStore _wellness;
	private readonly IRunComparisonStore _runs;
	private readonly IStrengthStore _strength;
	private readonly IActivityStore _activities;
	private readonly ThrottleService _throttle;
	private readonly TimeProvider _time;
	private readonly LocalCalendar _calendar;
	private readonly IGarminRawStore _raw;
	private readonly ISettingsStore _settings;

	/// <summary>Initializes a new instance of the <see cref="ExportService"/> class.</summary>
	/// <param name="rollups">The rollup store.</param>
	/// <param name="wellness">The wellness store.</param>
	/// <param name="runs">The run store.</param>
	/// <param name="strength">The strength store.</param>
	/// <param name="activityStore">The activity store.</param>
	/// <param name="throttle">The throttle service.</param>
	/// <param name="time">The clock.</param>
	/// <param name="calendar">The calendar that says which day is today.</param>
	/// <param name="raw">The Garmin raw store that holds the newest daily day.</param>
	/// <param name="settings">The settings store that holds the planned-Z2 ceilings and the weekly template.</param>
	public ExportService(IRollupStore rollups, IWellnessStore wellness, IRunComparisonStore runs, IStrengthStore strength, IActivityStore activityStore, ThrottleService throttle, TimeProvider time, LocalCalendar calendar, IGarminRawStore raw, ISettingsStore settings)
	{
		_rollups = rollups;
		_wellness = wellness;
		_runs = runs;
		_strength = strength;
		_activities = activityStore;
		_throttle = throttle;
		_time = time;
		_calendar = calendar;
		_raw = raw;
		_settings = settings;
	}

	/// <summary>Reads and computes every part of the export of an inclusive range.</summary>
	/// <param name="from">The first local day.</param>
	/// <param name="to">The last local day, not before <paramref name="from"/>.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The parts, ready for <see cref="MarkdownReport"/>.</returns>
	public async Task<ExportData> GetAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
	{
		var today = LocalCalendar.CurrentDay(_calendar.Today(_time), await _raw.GetNewestDailyDateAsync(cancellationToken).ConfigureAwait(false));
		var throttleToday = (await _throttle.GetAsync(today, today, cancellationToken).ConfigureAwait(false))[0];
		var throttleDays = await _throttle.GetAsync(from, to, cancellationToken).ConfigureAwait(false);
		var wellness = await _rollups.GetWellnessAsync(from, to, cancellationToken).ConfigureAwait(false);
		var activities = await _rollups.GetActivitiesAsync(from, to, cancellationToken).ConfigureAwait(false);
		var bodyReadings = await _rollups.GetBodyAsync(from, to, cancellationToken).ConfigureAwait(false);
		var days = await _wellness.GetDaysAsync(from, to, cancellationToken).ConfigureAwait(false);
		var body = await _wellness.GetBodyAsync(from, to, cancellationToken).ConfigureAwait(false);
		var runs = await _runs.GetRunsAsync(from, to, cancellationToken).ConfigureAwait(false);
		var sessions = await _strength.GetSessionsAsync(from, to, cancellationToken).ConfigureAwait(false);
		var everyActivity = await _activities.GetActivitiesAsync(from, to, cancellationToken).ConfigureAwait(false);
		var settings = await _settings.GetAsync(cancellationToken).ConfigureAwait(false);
		var classification = settings.RunClassification;
		return new ExportData(
			from,
			to,
			_time.GetUtcNow(),
			throttleToday,
			throttleDays,
			SummaryCalculator.Calculate(from, to, wellness, activities),
			WeeklyRollups.Calculate(from, to, wellness, activities, bodyReadings, runs, classification, settings.Targets, today),
			days,
			body,
			RunComparisons.Calculate(from, to, runs, classification),
			StrengthProgression.Calculate(from, to, sessions, settings.Targets),
			ActivityList.Calculate(from, to, everyActivity));
	}
}
