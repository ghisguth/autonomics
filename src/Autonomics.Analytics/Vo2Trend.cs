using System;
using System.Collections.Generic;
using System.Linq;

using Autonomics.Analytics.Rollups;
using Autonomics.Models;

namespace Autonomics.Analytics;

/// <summary>
/// The VO2 max trend (docs/architecture/ANALYTICS.md §9), ported from the POC's <c>analyze_vo2.py</c> (:28-61 and :122-167) with two fixes: the
/// series is a dense calendar interpolated by day so the 28-day window is 28 days (not 28 rows), and it starts and ends at real readings.
/// </summary>
public static class Vo2Trend
{
	/// <summary>The rolling window in calendar days.</summary>
	public const int WindowDays = 28;

	/// <summary>A phase shorter than this many days takes the type of its longer neighbour.</summary>
	public const int MinPhaseDays = 5;

	/// <summary>The smallest net change of the rolling mean that makes a rising or falling run an improvement or decline.</summary>
	public const decimal ChangeThreshold = 0.5m;

	/// <summary>Computes the trend of the whole history, unrounded.</summary>
	/// <param name="history">The <c>daily_wellness</c> rows, any order, one per day.</param>
	/// <returns>The trend, or <see langword="null"/> when no row has a VO2 max.</returns>
	public static Vo2TrendResult? Calculate(IEnumerable<Vo2Reading> history)
	{
		ArgumentNullException.ThrowIfNull(history);
		var rows = history.OrderBy(r => r.Date).ToList();
		var measured = rows.Where(r => r.Vo2Max is not null).ToList();
		if (measured.Count == 0)
		{
			return null;
		}

		var first = measured[0].Date;
		var count = measured[^1].Date.DayNumber - first.DayNumber + 1;
		var values = Interpolate(measured, first, count);
		var means = new decimal[count];
		for (var i = 0; i < count; i++)
		{
			var window = Math.Min(WindowDays, i + 1);
			var runningSum = 0m;
			for (var j = i - window + 1; j <= i; j++)
			{
				runningSum += values[j];
			}

			means[i] = runningSum / window;
		}

		var slopes = new decimal[count];
		for (var i = 1; i < count; i++)
		{
			slopes[i] = means[i] - means[i - 1];
		}

		var byDate = measured.ToDictionary(r => r.Date, r => r.Vo2Max);
		var days = Enumerable.Range(0, count)
			.Select(i => new Vo2TrendDay(first.AddDays(i), byDate.GetValueOrDefault(first.AddDays(i)), means[i], slopes[i]))
			.ToList();
		var segments = Absorb(Segment(means, slopes));
		var phases = segments
			.Select(s => Annotate(s, first, means, rows))
			.ToList();
		return new Vo2TrendResult(days, phases);
	}

	/// <summary>Computes the trend of the whole history and shapes it for a range: days of the range, phases overlapping it, output rounding.</summary>
	/// <param name="history">The <c>daily_wellness</c> rows of the whole history.</param>
	/// <param name="from">The first day of the range.</param>
	/// <param name="to">The last day of the range (inclusive).</param>
	/// <returns>The trend, or <see langword="null"/> when no row has a VO2 max.</returns>
	public static Vo2TrendDto? Build(IEnumerable<Vo2Reading> history, DateOnly from, DateOnly to)
	{
		var result = Calculate(history);
		if (result is null)
		{
			return null;
		}

		return new Vo2TrendDto
		{
			Days = [.. result.Days.Where(d => d.Date >= from && d.Date <= to).Select(d => new Vo2TrendDayDto
			{
				Date = d.Date,
				Vo2Max = d.Measured,
				RollingMean = Rounding.Round(d.RollingMean, 2),
				Slope = Rounding.Round(d.Slope, 4),
			})],
			Phases = [.. result.Phases.Where(p => p.End >= from && p.Start <= to).Select(p => new Vo2PhaseDto
			{
				Kind = p.Kind,
				Start = p.Start,
				End = p.End,
				Days = p.Days,
				StartMean = Rounding.Round(p.StartMean, 2),
				EndMean = Rounding.Round(p.EndMean, 2),
				Change = Rounding.Round(p.Change, 2),
				LoadAerobicHighAvg = Round(p.LoadAerobicHighAvg),
				LoadAerobicLowAvg = Round(p.LoadAerobicLowAvg),
				StressAvg = Round(p.StressAvg),
				HrvLastNightMsAvg = Round(p.HrvLastNightMsAvg),
			})],
		};
	}

	private static decimal? Round(decimal? value) => value is null ? null : Rounding.Round(value.Value, 2);

	// A dense calendar from the first to the last reading; the days between two readings are interpolated linearly by day.
	private static decimal[] Interpolate(List<Vo2Reading> measured, DateOnly first, int count)
	{
		var values = new decimal[count];
		for (var k = 0; k < measured.Count; k++)
		{
			var at = measured[k].Date.DayNumber - first.DayNumber;
			values[at] = measured[k].Vo2Max!.Value;
			if (k == 0)
			{
				continue;
			}

			var before = measured[k - 1].Date.DayNumber - first.DayNumber;
			for (var i = before + 1; i < at; i++)
			{
				values[i] = values[before] + ((values[at] - values[before]) * (i - before) / (at - before));
			}
		}

		return values;
	}

	// Runs of equal slope sign, typed by their net change (analyze_vo2.py :136-159).
	private static List<PhaseSegment> Segment(decimal[] means, decimal[] slopes)
	{
		var segments = new List<PhaseSegment>();
		var start = 0;
		while (start < means.Length)
		{
			var sign = Math.Sign(slopes[start]);
			var end = start;
			while (end + 1 < means.Length && Math.Sign(slopes[end + 1]) == sign)
			{
				end++;
			}

			var net = means[end] - means[start];
			var kind = sign == 1 && net >= ChangeThreshold ? Vo2PhaseKind.Improvement
				: sign == -1 && net <= -ChangeThreshold ? Vo2PhaseKind.Decline
				: Vo2PhaseKind.Plateau;
			segments.Add(new PhaseSegment(kind, start, end));
			start = end + 1;
		}

		return segments;
	}

	// analyze_vo2.py :39-61: a phase under MinPhaseDays takes the type of the longer neighbour (ties to the left), then equal neighbours merge, until stable.
	private static List<PhaseSegment> Absorb(List<PhaseSegment> segments)
	{
		var phases = segments;
		var changed = true;
		while (changed)
		{
			changed = false;
			phases = Merge(phases);
			if (phases.Count <= 1)
			{
				break;
			}

			for (var i = 0; i < phases.Count; i++)
			{
				if (phases[i].Length >= MinPhaseDays)
				{
					continue;
				}

				var left = i > 0 ? phases[i - 1].Length : 0;
				var right = i < phases.Count - 1 ? phases[i + 1].Length : 0;
				if (left == 0 && right == 0)
				{
					continue;
				}

				phases[i] = phases[i] with { Kind = left >= right ? phases[i - 1].Kind : phases[i + 1].Kind };
				changed = true;
				break;
			}
		}

		return Merge(phases);
	}

	private static List<PhaseSegment> Merge(List<PhaseSegment> phases)
	{
		var merged = new List<PhaseSegment>();
		foreach (var phase in phases)
		{
			if (merged.Count > 0 && merged[^1].Kind == phase.Kind)
			{
				merged[^1] = merged[^1] with { End = phase.End };
			}
			else
			{
				merged.Add(phase);
			}
		}

		return merged;
	}

	private static Vo2TrendPhase Annotate(PhaseSegment segment, DateOnly first, decimal[] means, List<Vo2Reading> rows)
	{
		var start = first.AddDays(segment.Start);
		var end = first.AddDays(segment.End);
		var inPhase = rows.Where(r => r.Date >= start && r.Date <= end).ToList();
		return new Vo2TrendPhase(
			segment.Kind,
			start,
			end,
			means[segment.Start],
			means[segment.End],
			Average(inPhase, r => r.LoadAerobicHigh),
			Average(inPhase, r => r.LoadAerobicLow),
			Average(inPhase, r => r.StressAvg),
			Average(inPhase, r => r.HrvLastNightMs));
	}

	private static decimal? Average(List<Vo2Reading> rows, Func<Vo2Reading, decimal?> select)
	{
		var values = rows.Select(select).OfType<decimal>().ToList();
		return values.Count == 0 ? null : values.Sum() / values.Count;
	}

	private sealed record PhaseSegment(Vo2PhaseKind Kind, int Start, int End)
	{
		public int Length => End - Start + 1;
	}
}
