using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

using Autonomics.Models;

namespace Autonomics.Analytics.Rollups;

/// <summary>The weekly digest: at most five one-sentence observations about the latest full week with data of a range, each fired only when its signal clears a stated threshold; weeks with nothing in it (<see cref="WeeklyRollups.IsEmpty"/>) are skipped for W and the baseline (docs/architecture/ANALYTICS.md §7).</summary>
public static class WeeklyDigest
{
	/// <summary>The relative HRV move that counts as a real change.</summary>
	private const decimal HrvThreshold = 0.10m;

	/// <summary>The resting-heart-rate move, in bpm, that counts as a real change.</summary>
	private const decimal RestingHrThreshold = 2.0m;

	/// <summary>The load ratio at or above which a week is much more loaded than its baseline.</summary>
	private const decimal LoadHighRatio = 1.5m;

	/// <summary>The load ratio at or below which a week is much less loaded than its baseline.</summary>
	private const decimal LoadLowRatio = 0.5m;

	/// <summary>The weight-mean move, in kg, that counts as a real trend.</summary>
	private const decimal WeightThresholdKg = 1.0m;

	/// <summary>The distance-per-heartbeat change that counts as a real efficiency move.</summary>
	private const decimal LongRunThreshold = 0.05m;

	/// <summary>A baseline long run matches the digest week's median distance from this factor up.</summary>
	private const decimal MatchLowFactor = 0.75m;

	/// <summary>A baseline long run matches the digest week's median distance from this factor down.</summary>
	private const decimal MatchHighFactor = 1.25m;

	/// <summary>Computes the digest of a range's weeks and the range's long-Z2 sessions.</summary>
	/// <param name="weeks">The weekly rollups of the range, oldest first.</param>
	/// <param name="longZ2Runs">The <c>longZ2</c> sessions the Runs page shows for the range.</param>
	/// <returns>The digest week's Monday (null without a full week) and the observations, in topic order.</returns>
	public static (DateOnly? DigestWeekStart, IReadOnlyList<DigestObservationDto> Digest) Calculate(IReadOnlyList<WeeklyRollupDto> weeks, IReadOnlyList<RunComparisonSessionDto> longZ2Runs)
	{
		var full = weeks.Where(w => w.Days == 7 && !WeeklyRollups.IsEmpty(w)).ToList();
		if (full.Count == 0)
		{
			return (null, []);
		}

		var week = full[^1];
		var baseline = full.Where(k => k.WeekStart < week.WeekStart).TakeLast(4).ToList();
		if (baseline.Count < 2)
		{
			return (week.WeekStart, []);
		}

		var digest = new List<DigestObservationDto>();
		var hrv = Hrv(week, baseline);
		if (hrv is not null)
		{
			digest.Add(hrv);
		}

		if (RestingHr(week, baseline) is { } restingHr)
		{
			digest.Add(restingHr);
		}

		if (hrv is null && Load(week, baseline) is { } load)
		{
			digest.Add(load);
		}

		if (LongRun(week, baseline, longZ2Runs) is { } longRun)
		{
			digest.Add(longRun);
		}

		if (Weight(full) is { } weight)
		{
			digest.Add(weight);
		}

		return (week.WeekStart, digest);
	}

	private static DigestObservationDto? Hrv(WeeklyRollupDto week, List<WeeklyRollupDto> baseline)
	{
		if (week.DaysWithData < 4 || week.Wellness.HrvLastNightMs is not { } value)
		{
			return null;
		}

		var values = BaselineValues(baseline, w => w.Wellness.HrvLastNightMs);
		if (values.Count < 2)
		{
			return null;
		}

		var mean = values.Average();
		if (mean <= 0m || Math.Abs(value - mean) / mean < HrvThreshold)
		{
			return null;
		}

		var printed = Rounding.Round(value, 1);
		var printedBaseline = Rounding.Round(mean, 1);
		var percent = Rounding.Round(Math.Abs(value - mean) / mean * 100m, 0);
		var direction = value > mean ? "above" : "below";
		var text = string.Create(CultureInfo.InvariantCulture, $"HRV averaged {printed:0.0} ms, {percent:0}% {direction} the previous {baseline.Count} weeks ({printedBaseline:0.0} ms)");
		return new DigestObservationDto
		{
			Topic = DigestTopic.Hrv,
			Text = LoadClause(week, baseline, text),
			Value = printed,
			Baseline = printedBaseline,
		};
	}

	private static DigestObservationDto? RestingHr(WeeklyRollupDto week, List<WeeklyRollupDto> baseline)
	{
		if (week.DaysWithData < 4 || week.Wellness.RestingHrBpm is not { } value)
		{
			return null;
		}

		var values = BaselineValues(baseline, w => w.Wellness.RestingHrBpm);
		if (values.Count < 2)
		{
			return null;
		}

		var mean = values.Average();
		if (Math.Abs(value - mean) < RestingHrThreshold)
		{
			return null;
		}

		var printed = Rounding.Round(value, 1);
		var printedBaseline = Rounding.Round(mean, 1);
		var delta = Rounding.Round(Math.Abs(value - mean), 1);
		var direction = value > mean ? "above" : "below";
		var text = string.Create(CultureInfo.InvariantCulture, $"Resting HR averaged {printed:0.0} bpm, {delta:0.0} bpm {direction} the previous {baseline.Count} weeks ({printedBaseline:0.0} bpm)");
		return new DigestObservationDto { Topic = DigestTopic.RestingHr, Text = text, Value = printed, Baseline = printedBaseline };
	}

	private static DigestObservationDto? Load(WeeklyRollupDto week, List<WeeklyRollupDto> baseline)
	{
		var mean = baseline.Average(w => w.Training.TotalLoad);
		if (mean <= 0m)
		{
			return null;
		}

		var value = week.Training.TotalLoad;
		var ratio = value / mean;
		if (ratio is > LoadLowRatio and < LoadHighRatio)
		{
			return null;
		}

		var printedBaseline = Rounding.Round(mean, 1);
		var percent = Rounding.Round(Math.Abs(value - mean) / mean * 100m, 0);
		var direction = value > mean ? "above" : "below";
		var text = string.Create(CultureInfo.InvariantCulture, $"Total load {value:0.0}, {percent:0}% {direction} the previous {baseline.Count}-week average ({printedBaseline:0.0})");
		return new DigestObservationDto { Topic = DigestTopic.Load, Text = text, Value = value, Baseline = printedBaseline };
	}

	private static DigestObservationDto? LongRun(WeeklyRollupDto week, List<WeeklyRollupDto> baseline, IReadOnlyList<RunComparisonSessionDto> longZ2Runs)
	{
		var weekRuns = longZ2Runs.Where(r => InWeek(r.Date, week.WeekStart) && Usable(r)).ToList();
		if (weekRuns.Count == 0)
		{
			return null;
		}

		var medianDistance = Median(weekRuns.Select(r => r.DistanceKm!.Value));
		var baselineStarts = baseline.Select(b => b.WeekStart).ToHashSet();
		var baselineRuns = longZ2Runs
			.Where(r => baselineStarts.Contains(WeeklyRollups.WeekStart(r.Date)) && Usable(r))
			.Where(r => r.DistanceKm >= medianDistance * MatchLowFactor && r.DistanceKm <= medianDistance * MatchHighFactor)
			.ToList();
		if (baselineRuns.Count < 2)
		{
			return null;
		}

		var weekPace = Median(weekRuns.Select(r => r.AvgPaceSPerKm!.Value));
		var weekHr = Median(weekRuns.Select(r => (decimal)r.AvgHrBpm!.Value));
		var baselinePace = Median(baselineRuns.Select(r => r.AvgPaceSPerKm!.Value));
		var baselineHr = Median(baselineRuns.Select(r => (decimal)r.AvgHrBpm!.Value));
		var weekEfficiency = Efficiency(weekPace, weekHr);
		var baselineEfficiency = Efficiency(baselinePace, baselineHr);
		var change = (weekEfficiency - baselineEfficiency) / baselineEfficiency;
		if (Math.Abs(change) < LongRunThreshold)
		{
			return null;
		}

		var percent = Rounding.Round(Math.Abs(change) * 100m, 0);
		var direction = change > 0m ? "more" : "less";
		var head = weekRuns.Count == 1 ? "Long Z2 run" : string.Create(CultureInfo.InvariantCulture, $"Long Z2 runs (median of {weekRuns.Count})");
		var text = string.Create(
			CultureInfo.InvariantCulture,
			$"{head} at {Pace(weekPace)}/km and {Hr(weekHr)} bpm, against {Pace(baselinePace)}/km and {Hr(baselineHr)} bpm over the {baselineRuns.Count} long runs of the previous {baseline.Count} weeks: {percent:0}% {direction} distance per heartbeat");
		return new DigestObservationDto
		{
			Topic = DigestTopic.LongRun,
			Text = text,
			Value = Rounding.Round(weekEfficiency, 3),
			Baseline = Rounding.Round(baselineEfficiency, 3),
		};
	}

	private static DigestObservationDto? Weight(List<WeeklyRollupDto> full)
	{
		if (full.Count < 8)
		{
			return null;
		}

		var last = full.TakeLast(4).ToList();
		var before = full.TakeLast(8).Take(4).ToList();
		var lastWeights = last.Select(w => w.Body.WeightKg).OfType<decimal>().ToList();
		var beforeWeights = before.Select(w => w.Body.WeightKg).OfType<decimal>().ToList();
		if (lastWeights.Count < 2 || beforeWeights.Count < 2)
		{
			return null;
		}

		var lastMean = lastWeights.Average();
		var beforeMean = beforeWeights.Average();
		var delta = lastMean - beforeMean;
		if (Math.Abs(delta) < WeightThresholdKg)
		{
			return null;
		}

		var printedLast = Rounding.Round(lastMean, 2);
		var printedBefore = Rounding.Round(beforeMean, 2);
		var printedDelta = Rounding.Round(Math.Abs(delta), 2);
		var rate = Rounding.Round(Math.Abs(delta) / 4m, 2);
		var direction = delta > 0m ? "above" : "below";
		var text = string.Create(CultureInfo.InvariantCulture, $"Weight averaged {printedLast:0.00} kg over the last 4 weeks, {printedDelta:0.00} kg {direction} the 4 weeks before ({printedBefore:0.00} kg), {rate:0.00} kg/week");
		var fatFree = FatFreeClause(last, before);
		return new DigestObservationDto
		{
			Topic = DigestTopic.Weight,
			Text = fatFree is null ? text : string.Concat(text, "; fat-free mass ", fatFree, " kg"),
			Value = printedLast,
			Baseline = printedBefore,
		};
	}

	private static string? FatFreeClause(List<WeeklyRollupDto> last, List<WeeklyRollupDto> before)
	{
		var lastValues = last.Select(w => w.Body.FatFreeKg).OfType<decimal>().ToList();
		var beforeValues = before.Select(w => w.Body.FatFreeKg).OfType<decimal>().ToList();
		if (lastValues.Count < 2 || beforeValues.Count < 2)
		{
			return null;
		}

		var change = Rounding.Round(lastValues.Average() - beforeValues.Average(), 2);
		return change.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture);
	}

	private static string LoadClause(WeeklyRollupDto week, List<WeeklyRollupDto> baseline, string text)
	{
		var mean = baseline.Average(w => w.Training.TotalLoad);
		if (mean <= 0m)
		{
			return text;
		}

		var value = week.Training.TotalLoad;
		var percent = Rounding.Round(Math.Abs(value - mean) / mean * 100m, 0);
		var word = percent == 0m ? "unchanged" : value > mean ? "higher" : "lower";
		return string.Create(CultureInfo.InvariantCulture, $"{text}, while total load was {percent:0}% {word} ({value:0.0} vs {Rounding.Round(mean, 1):0.0})");
	}

	private static List<decimal> BaselineValues(List<WeeklyRollupDto> baseline, Func<WeeklyRollupDto, decimal?> select) =>
		[.. baseline.Select(select).OfType<decimal>()];

	private static bool Usable(RunComparisonSessionDto run) => run.AvgPaceSPerKm is not null && run.AvgHrBpm is not null && run.DistanceKm is not null;

	private static bool InWeek(DateOnly date, DateOnly monday) => date >= monday && date <= monday.AddDays(6);

	private static decimal Efficiency(decimal paceSPerKm, decimal hrBpm) => 60000m / (paceSPerKm * hrBpm);

	private static string Pace(decimal seconds)
	{
		var whole = (int)Rounding.Round(seconds, 0);
		return string.Create(CultureInfo.InvariantCulture, $"{whole / 60}:{whole % 60:00}");
	}

	private static string Hr(decimal hrBpm) => hrBpm.ToString(CultureInfo.InvariantCulture);

	private static decimal Median(IEnumerable<decimal> values)
	{
		var sorted = values.Order().ToList();
		var middle = sorted.Count / 2;
		return sorted.Count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2m;
	}
}
