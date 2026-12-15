using System;
using System.Collections.Generic;
using System.Linq;

using Autonomics.Analytics.Rollups;
using Autonomics.Models;

namespace Autonomics.Analytics.Hypotheses;

/// <summary>
/// Builds the dense Monday-Sunday weeks the hypothesis engine reads (docs/architecture/ANALYTICS.md §12): one
/// row per week from the earliest to the latest reading, empty weeks included, so a lag is a row shift.
/// </summary>
public static class HypothesisWeeks
{
	/// <summary>Builds one week per Monday-Sunday week between the earliest and the latest reading.</summary>
	/// <param name="wellness">The <c>daily_wellness</c> days; their order is not trusted.</param>
	/// <param name="body">The <c>body_measurements</c> readings.</param>
	/// <returns>The weeks, oldest first; empty without any input.</returns>
	public static IReadOnlyList<HypothesisWeek> Build(IEnumerable<WellnessDay> wellness, IEnumerable<BodyReading> body)
	{
		ArgumentNullException.ThrowIfNull(wellness);
		ArgumentNullException.ThrowIfNull(body);
		var days = wellness.ToList();
		var readings = body.ToList();
		DateOnly? earliest = null;
		DateOnly? latest = null;
		foreach (var day in days)
		{
			if (earliest is null || day.Date < earliest)
			{
				earliest = day.Date;
			}

			if (latest is null || day.Date > latest)
			{
				latest = day.Date;
			}
		}

		foreach (var reading in readings)
		{
			if (earliest is null || reading.Date < earliest)
			{
				earliest = reading.Date;
			}

			if (latest is null || reading.Date > latest)
			{
				latest = reading.Date;
			}
		}

		if (earliest is null || latest is null)
		{
			return [];
		}

		var dayGroups = days.GroupBy(d => WeeklyRollups.WeekStart(d.Date)).ToDictionary(g => g.Key, g => g.ToList());
		var readingGroups = readings
			.OrderBy(b => b.MeasuredLocal)
			.ThenBy(b => b.Seq)
			.GroupBy(b => WeeklyRollups.WeekStart(b.Date))
			.ToDictionary(g => g.Key, g => g.ToList());
		var weeks = new List<HypothesisWeek>();
		for (var monday = WeeklyRollups.WeekStart(earliest.Value); monday <= WeeklyRollups.WeekStart(latest.Value); monday = monday.AddDays(7))
		{
			var weekDays = dayGroups.GetValueOrDefault(monday) ?? [];
			var weekReadings = readingGroups.GetValueOrDefault(monday) ?? [];
			weeks.Add(new HypothesisWeek
			{
				WeekStart = monday,
				Vo2Max = LatestVo2Max(weekDays),
				RestingHrBpm = Mean(weekDays, d => d.RestingHrBpm),
				HrvLastNightMs = Mean(weekDays, d => d.HrvLastNightMs),
				SleepScore = Mean(weekDays, d => d.SleepScore),
				StressAvg = Mean(weekDays, d => d.StressAvg),
				LoadAerobicLow = Mean(weekDays, d => d.LoadAerobicLow),
				LoadAerobicHigh = Mean(weekDays, d => d.LoadAerobicHigh),
				LoadAnaerobic = Mean(weekDays, d => d.LoadAnaerobic),
				Acwr = Mean(weekDays, d => d.Acwr),
				Steps = Sum(weekDays, d => d.Steps),
				WeightKg = (double?)LastValue(weekReadings, r => r.WeightKg),
				BodyFatPercent = (double?)LastValue(weekReadings, r => r.BodyFatPercent),
			});
		}

		return weeks;
	}

	// The decimal mean of the days that have a value, cast once; a 0 is a value.
	private static double? Mean(List<WellnessDay> days, Func<WellnessDay, decimal?> select)
	{
		var values = days.Select(select).OfType<decimal>().ToList();
		return values.Count == 0 ? null : (double)values.Average();
	}

	private static double? Sum(List<WellnessDay> days, Func<WellnessDay, decimal?> select)
	{
		var values = days.Select(select).OfType<decimal>().ToList();
		return values.Count == 0 ? null : (double)values.Sum();
	}

	// The value of the latest day of the week that has one; the input order is not trusted.
	private static double? LatestVo2Max(List<WellnessDay> days) =>
		(double?)days.Where(d => d.Vo2Max.HasValue).OrderBy(d => d.Date).Select(d => d.Vo2Max).LastOrDefault();

	// Each column takes its own last value over the readings ordered by time then seq; tape readings carry none.
	private static decimal? LastValue(List<BodyReading> readings, Func<WeeklyBodyDto, decimal?> select) =>
		readings.Select(r => select(r.Values)).OfType<decimal>().Cast<decimal?>().LastOrDefault();
}
