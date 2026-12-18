using System;
using System.Collections.Generic;
using System.Linq;

using Autonomics.Models;

namespace Autonomics.Analytics;

/// <summary>
/// The Readiness Throttle calculator (docs/architecture/ANALYTICS.md §8): for each day, HRV, sleep and readiness are judged against
/// their own rolling baseline, and the condition is red when HRV fired or sleep and readiness both did. Every evaluation window ends
/// on the judged day, inclusive; the baseline window ends <see cref="ThrottleSettings.BaselineGapDays"/> days before it, so a recent
/// trough cannot pull its own baseline down. The short-sleep and the HRV-falling signals never vote and never turn a day red; they
/// hold the intervals of a Green day's directive. A day without a row or a null cell is skipped, never read as 0. A day carrying a
/// tag in <see cref="ThrottleSettings.BaselineExcludedTags"/> leaves the two baseline windows; every other window keeps it. A
/// <c>deload</c> week of the training block calendar replaces the directive's strength guidance with 2 sets at 3–4 RIR.
/// </summary>
public sealed class ReadinessThrottle
{
	private const string GreenClearedDirective = "Z4/Z5 work cleared, 100% strength volume.";
	private const string GreenStrengthClause = "Threshold and 100% strength cleared";
	private const string RedDirective = "Z1/Z2 cardio only, about 30% fewer working sets (3 to 2) at the same working weights.";

	// A deload week replaces the strength-volume clause with the deload set guidance (Decision D2, Option A); it never
	// contradicts the 100%-strength text, and it composes with the Green day's hold-intervals reasons.
	private const string DeloadClause = "deload week (2 sets, 3–4 RIR)";
	private const string GreenDeloadClearedDirective = "Z4/Z5 work cleared; " + DeloadClause + ".";
	private const string GreenDeloadStrengthClause = "Threshold cleared";
	private const string RedDeloadDirective = "Z1/Z2 cardio only; " + DeloadClause + ".";

	/// <summary>A standard deviation needs two values, whatever the configured minimum says.</summary>
	private const int LeastBaselineValues = 2;

	private static readonly string[] LowStatuses = ["LOW", "UNBALANCED", "POOR"];

	private readonly ThrottleSettings _settings;
	private readonly TrainingCalendarSettings? _calendar;

	/// <summary>Initializes a new instance of the <see cref="ReadinessThrottle"/> class.</summary>
	/// <param name="settings">The throttle configuration.</param>
	/// <param name="calendar">The training block calendar, or <see langword="null"/> for no calendar context; a <c>deload</c> week softens the strength guidance.</param>
	public ReadinessThrottle(ThrottleSettings settings, TrainingCalendarSettings? calendar = null)
	{
		ArgumentNullException.ThrowIfNull(settings);
		_settings = settings;
		_calendar = calendar;
	}

	/// <summary>Evaluates every calendar day of an inclusive range.</summary>
	/// <param name="days">
	/// The wellness days available, in any order (a repeated date keeps the last); they should reach back
	/// <see cref="ThrottleSettings.BaselineDays"/> + <see cref="ThrottleSettings.BaselineGapDays"/> days before <paramref name="from"/>,
	/// or the first days have a shorter baseline.
	/// </param>
	/// <param name="dayTags">The tagged days; a day carrying a tag in BaselineExcludedTags leaves the baseline windows.</param>
	/// <param name="from">The first day.</param>
	/// <param name="to">The last day, not before <paramref name="from"/>.</param>
	/// <returns>One entry per day, ascending; a day without data is <see cref="ThrottleCondition.Unknown"/>.</returns>
	public IReadOnlyList<ThrottleDayDto> Evaluate(IEnumerable<ThrottleDay> days, IEnumerable<DayTagsDto> dayTags, DateOnly from, DateOnly to)
	{
		ArgumentNullException.ThrowIfNull(days);
		ArgumentNullException.ThrowIfNull(dayTags);
		if (to < from)
		{
			throw new ArgumentException("The range must not end before it starts.", nameof(to));
		}

		var byDate = new Dictionary<DateOnly, ThrottleDay>();
		foreach (var day in days)
		{
			byDate[day.Date] = day;
		}

		// Days carrying an excluded tag leave the two baseline windows only; the averages, the status and short-sleep windows keep them.
		var excluded = dayTags.Where(d => d.Tags.Any(tag => _settings.BaselineExcludedTags.Contains(tag))).Select(d => d.Date).ToHashSet();
		var baselineByDate = excluded.Count == 0 ? byDate : byDate.Where(p => !excluded.Contains(p.Key)).ToDictionary();

		var overnightDates = byDate.Values.Where(HasOvernightValue).Select(d => d.Date).Order().ToList();
		var result = new List<ThrottleDayDto>(to.DayNumber - from.DayNumber + 1);
		var pointer = 0;
		for (var date = from; date <= to; date = date.AddDays(1))
		{
			while (pointer < overnightDates.Count && overnightDates[pointer] <= date)
			{
				pointer++;
			}

			result.Add(EvaluateDay(byDate, baselineByDate, date, pointer > 0 ? overnightDates[pointer - 1] : null, TrainingCalendar.Resolve(_calendar, date)));
		}

		return result;
	}

	/// <summary>A day has overnight data when at least one of the four cells has a value.</summary>
	private static bool HasOvernightValue(ThrottleDay day) => day.HrvLastNightMs is not null || day.SleepScore is not null || day.ReadinessScore is not null || day.SleepS is not null;

	private static List<double> Window(Dictionary<DateOnly, ThrottleDay> byDate, DateOnly end, int length, Func<ThrottleDay, double?> cell)
	{
		var values = new List<double>(length);
		for (var i = 0; i < length; i++)
		{
			if (byDate.TryGetValue(end.AddDays(-i), out var day) && cell(day) is { } value)
			{
				values.Add(value);
			}
		}

		return values;
	}

	private static double? Mean(List<double> values) => values.Count == 0 ? null : values.Average();

	private static double SampleStandardDeviation(List<double> values, double mean) => Math.Sqrt(values.Sum(v => (v - mean) * (v - mean)) / (values.Count - 1));

	/// <summary>The percentile by linear interpolation between closest ranks, h = (n - 1) * p / 100 (numpy's default).</summary>
	private static double Percentile(List<double> values, double percentile)
	{
		var sorted = values.Order().ToList();
		var h = (sorted.Count - 1) * percentile / 100.0;
		var low = (int)Math.Floor(h);
		var high = Math.Min(low + 1, sorted.Count - 1);
		return sorted[low] + ((h - low) * (sorted[high] - sorted[low]));
	}

	private static ThrottleVerdict Judge(bool evaluable, bool fired) => fired ? ThrottleVerdict.Fired : evaluable ? ThrottleVerdict.Clear : ThrottleVerdict.NoData;

	private ThrottleDayDto EvaluateDay(Dictionary<DateOnly, ThrottleDay> byDate, Dictionary<DateOnly, ThrottleDay> baselineByDate, DateOnly date, DateOnly? latestOvernightDate, TrainingCalendarDayDto? calendarDay)
	{
		var hrv = Hrv(byDate, baselineByDate, date);
		var sleep = Floor(byDate, baselineByDate, date, d => d.SleepScore, _settings.SleepAverageDays, _settings.SleepFloorPercentile, falling: false);
		var readiness = Floor(byDate, baselineByDate, date, d => d.ReadinessScore, _settings.ReadinessAverageDays, _settings.ReadinessFloorPercentile, falling: true);
		var shortSleep = ShortSleep(byDate, date);
		var hrvFalling = HrvFalling(byDate, baselineByDate, hrv, date);

		var evaluable = new[] { hrv, sleep, readiness }.Count(s => s.Verdict != ThrottleVerdict.NoData);
		var condition = evaluable < _settings.MinimumSignals
			? ThrottleCondition.Unknown
			: hrv.Verdict == ThrottleVerdict.Fired || (sleep.Verdict == ThrottleVerdict.Fired && readiness.Verdict == ThrottleVerdict.Fired)
				? ThrottleCondition.Red
				: ThrottleCondition.Green;
		var deload = calendarDay is { WeekType: TrainingWeekType.Deload };
		var directive = condition switch
		{
			ThrottleCondition.Green => GreenDirective(hrv, hrvFalling, shortSleep, deload),
			ThrottleCondition.Red => deload ? RedDeloadDirective : RedDirective,
			ThrottleCondition.Unknown => null,
			_ => null,
		};

		return new ThrottleDayDto { Date = date, Condition = condition, Directive = directive, Hrv = hrv, Sleep = sleep, Readiness = readiness, ShortSleep = shortSleep, HrvFalling = hrvFalling, LatestOvernightDate = latestOvernightDate, TrainingCalendar = calendarDay };
	}

	/// <summary>
	/// The Green directive, built from clauses: the strength clause, then one hold-intervals clause listing the fired
	/// reasons in a fixed order (short sleep, HRV falling, the optional interval floor), or the cleared text when none
	/// fired. A deload week replaces the strength clause with the deload set guidance.
	/// </summary>
	private string GreenDirective(ThrottleSignalDto hrv, ThrottleHrvFallingDto hrvFalling, ThrottleShortSleepDto shortSleep, bool deload)
	{
		var holds = new List<string>();
		if (shortSleep.Verdict == ThrottleVerdict.Fired)
		{
			holds.Add("short sleep");
		}

		if (hrvFalling.Verdict == ThrottleVerdict.Fired)
		{
			holds.Add("HRV falling");
		}

		if (_settings.HrvIntervalsFloorMs is { } floor && hrv.Value is { } average && average < floor)
		{
			holds.Add("HRV below interval floor");
		}

		if (holds.Count == 0)
		{
			return deload ? GreenDeloadClearedDirective : GreenClearedDirective;
		}

		var reasons = string.Join(", ", holds);
		return deload ? $"{GreenDeloadStrengthClause}, hold intervals ({reasons}); {DeloadClause}." : $"{GreenStrengthClause}; hold intervals ({reasons}).";
	}

	/// <summary>
	/// The non-voting HRV-falling signal: the 7-day HRV average fell by more than <see cref="ThrottleSettings.HrvFallingSdMultiplier"/>
	/// baseline standard deviations over the last <see cref="ThrottleSettings.HrvFallingDays"/> days and last night's HRV is strictly
	/// below the HRV floor. It never counts toward MinimumSignals and never turns a day Red.
	/// </summary>
	private ThrottleHrvFallingDto HrvFalling(Dictionary<DateOnly, ThrottleDay> byDate, Dictionary<DateOnly, ThrottleDay> baselineByDate, ThrottleSignalDto hrv, DateOnly date)
	{
		// The baseline window and its tag exclusions are the HRV signal's, so the drop is judged against the same spread.
		var baseline = Window(baselineByDate, date.AddDays(-_settings.BaselineGapDays), _settings.BaselineDays, d => d.HrvLastNightMs);
		double? dropThreshold = null;
		if (HasBaseline(baseline.Count))
		{
			var mean = baseline.Average();
			dropThreshold = _settings.HrvFallingSdMultiplier * SampleStandardDeviation(baseline, mean);
		}

		var previousValue = Mean(Window(byDate, date.AddDays(-_settings.HrvFallingDays), _settings.HrvAverageDays, d => d.HrvLastNightMs));
		var lastNightMs = byDate.TryGetValue(date, out var today) ? today.HrvLastNightMs : null;
		var evaluable = hrv.Value is not null && hrv.Threshold is not null && previousValue is not null && lastNightMs is not null && dropThreshold is not null;
		var fired = evaluable && previousValue!.Value - hrv.Value!.Value > dropThreshold!.Value && lastNightMs!.Value < hrv.Threshold!.Value;
		return new ThrottleHrvFallingDto
		{
			Verdict = Judge(evaluable, fired),
			PreviousValue = previousValue,
			DropThreshold = dropThreshold,
			LastNightMs = lastNightMs,
		};
	}

	private ThrottleShortSleepDto ShortSleep(Dictionary<DateOnly, ThrottleDay> byDate, DateOnly date)
	{
		var nights = Window(byDate, date, _settings.ShortSleepNights, d => d.SleepS);
		var nightsInWindow = nights.Count;
		int? shortestSleepS = nightsInWindow == 0 ? null : (int)nights.Min();
		var fired = shortestSleepS is { } shortest && shortest < Math.Round(_settings.ShortSleepHours * 3600.0, MidpointRounding.AwayFromZero);
		var evaluable = nightsInWindow == _settings.ShortSleepNights;
		return new ThrottleShortSleepDto
		{
			Verdict = Judge(evaluable, fired),
			ShortestSleepS = shortestSleepS,
			NightsInWindow = nightsInWindow,
		};
	}

	private bool HasBaseline(int count) => count >= Math.Max(_settings.MinimumBaselineDays, LeastBaselineValues);

	private ThrottleSignalDto Hrv(Dictionary<DateOnly, ThrottleDay> byDate, Dictionary<DateOnly, ThrottleDay> baselineByDate, DateOnly date)
	{
		var baseline = Window(baselineByDate, date.AddDays(-_settings.BaselineGapDays), _settings.BaselineDays, d => d.HrvLastNightMs);
		var value = Mean(Window(byDate, date, _settings.HrvAverageDays, d => d.HrvLastNightMs));
		double? mean = null;
		double? threshold = null;
		if (HasBaseline(baseline.Count))
		{
			mean = baseline.Average();
			threshold = mean - (_settings.HrvSdMultiplier * SampleStandardDeviation(baseline, mean.Value));
		}

		var averageEvaluable = value is not null && threshold is not null;
		var lowDays = LowStatusDays(byDate, date);
		var fired = (averageEvaluable && value < threshold) || lowDays >= _settings.HrvStatusMinimumDays;
		return new ThrottleSignalDto
		{
			Verdict = Judge(averageEvaluable, fired),
			Value = value,
			Baseline = mean,
			Threshold = threshold,
			BaselineCount = baseline.Count,
			LowStatusDays = lowDays,
		};
	}

	/// <summary>Counts the low statuses among the days of the status window that have one; <see langword="null"/> when none has (NONE and null are no status).</summary>
	private int? LowStatusDays(Dictionary<DateOnly, ThrottleDay> byDate, DateOnly date)
	{
		var withStatus = 0;
		var low = 0;
		for (var i = 0; i < _settings.HrvStatusDays; i++)
		{
			if (!byDate.TryGetValue(date.AddDays(-i), out var day) || string.IsNullOrWhiteSpace(day.HrvStatus))
			{
				continue;
			}

			var status = day.HrvStatus.Trim();
			if (string.Equals(status, "NONE", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}

			withStatus++;
			if (LowStatuses.Contains(status, StringComparer.OrdinalIgnoreCase))
			{
				low++;
			}
		}

		return withStatus == 0 ? null : low;
	}

	private ThrottleSignalDto Floor(Dictionary<DateOnly, ThrottleDay> byDate, Dictionary<DateOnly, ThrottleDay> baselineByDate, DateOnly date, Func<ThrottleDay, double?> cell, int averageDays, double percentile, bool falling)
	{
		var baseline = Window(baselineByDate, date.AddDays(-_settings.BaselineGapDays), _settings.BaselineDays, cell);
		var value = Mean(Window(byDate, date, averageDays, cell));
		var previous = falling ? Mean(Window(byDate, date.AddDays(-1), averageDays, cell)) : null;
		double? mean = null;
		double? threshold = null;
		if (HasBaseline(baseline.Count))
		{
			mean = baseline.Average();
			threshold = Percentile(baseline, percentile);
		}

		var evaluable = value is not null && threshold is not null;
		var below = evaluable && value < threshold;
		var fired = below && (!falling || value < previous);
		return new ThrottleSignalDto
		{
			Verdict = Judge(evaluable, fired),
			Value = value,
			Baseline = mean,
			Threshold = threshold,
			BaselineCount = baseline.Count,
			PreviousValue = previous,
		};
	}
}
