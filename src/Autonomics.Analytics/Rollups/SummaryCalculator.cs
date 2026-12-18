using System;
using System.Collections.Generic;
using System.Linq;

using Autonomics.Models;

namespace Autonomics.Analytics.Rollups;

/// <summary>The executive key numbers of a range (docs/architecture/ANALYTICS.md §7).</summary>
public static class SummaryCalculator
{
	/// <summary>Computes the summary of an inclusive range; rows outside it are ignored.</summary>
	/// <param name="from">The first day.</param>
	/// <param name="to">The last day.</param>
	/// <param name="wellness">The <c>daily_wellness</c> rows.</param>
	/// <param name="activities">The activities.</param>
	/// <param name="calendar">The training block calendar, or <see langword="null"/> for no calendar context.</param>
	/// <returns>The summary.</returns>
	public static SummaryResponse Calculate(DateOnly from, DateOnly to, IEnumerable<WellnessDay> wellness, IEnumerable<ActivityFacts> activities, TrainingCalendarSettings? calendar = null)
	{
		ArgumentNullException.ThrowIfNull(wellness);
		ArgumentNullException.ThrowIfNull(activities);
		var days = wellness.Where(d => d.Date >= from && d.Date <= to).ToList();
		var training = TrainingRollup.Of([.. activities.Where(a => a.Date >= from && a.Date <= to)]);
		return new SummaryResponse
		{
			From = from,
			To = to,
			Days = to.DayNumber - from.DayNumber + 1,
			DaysWithData = days.Count,
			Vo2Max = Vo2Range(days),
			HrvLastNightMsAvg = Rounding.Mean(days, d => d.HrvLastNightMs),
			RestingHrBpmAvg = Rounding.Mean(days, d => d.RestingHrBpm),
			SleepScoreAvg = Rounding.Mean(days, d => d.SleepScore),
			ReadinessScoreAvg = Rounding.Mean(days, d => d.ReadinessScore),
			StressAvg = Rounding.Mean(days, d => d.StressAvg),
			RunSessions = training.RunSessions,
			RunDistanceKm = training.RunDistanceKm,
			RunTimeS = training.RunTimeS,
			StrengthSessions = training.StrengthSessions,
			SwimSessions = training.SwimSessions,
			TotalLoad = training.TotalLoad,
			TrainingCalendar = TrainingCalendar.Resolve(calendar, to),
		};
	}

	private static Vo2RangeDto Vo2Range(List<WellnessDay> days)
	{
		var readings = days.Where(d => d.Vo2Max is not null).OrderBy(d => d.Date).ToList();
		if (readings.Count == 0)
		{
			return new Vo2RangeDto();
		}

		var first = readings[0];
		var latest = readings[^1];
		return new Vo2RangeDto
		{
			First = first.Vo2Max,
			FirstDate = first.Date,
			Latest = latest.Vo2Max,
			LatestDate = latest.Date,
			Change = latest.Vo2Max - first.Vo2Max,
		};
	}
}
