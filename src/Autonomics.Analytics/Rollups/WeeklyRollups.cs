using System;
using System.Collections.Generic;
using System.Linq;

using Autonomics.Analytics.Runs;
using Autonomics.Models;

namespace Autonomics.Analytics.Rollups;

/// <summary>Monday-Sunday weekly rollups of a range, clipped to the range (docs/architecture/ANALYTICS.md §7).</summary>
public static class WeeklyRollups
{
	/// <summary>Gets the Monday of the week a day belongs to.</summary>
	/// <param name="day">The day.</param>
	/// <returns>The Monday on or before <paramref name="day"/>.</returns>
	public static DateOnly WeekStart(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

	/// <summary>The comparison window shared by the weekly digest and the weekly review (M6.80): the full non-empty weeks of the range, oldest first, and the baseline B — the up to 4 full non-empty weeks right before the last of them (W); W is never in B.</summary>
	/// <param name="weeks">The weekly rollups of the range, oldest first.</param>
	/// <returns>The full non-empty weeks and the baseline weeks.</returns>
	public static (IReadOnlyList<WeeklyRollupDto> Full, IReadOnlyList<WeeklyRollupDto> Baseline) Window(IReadOnlyList<WeeklyRollupDto> weeks)
	{
		ArgumentNullException.ThrowIfNull(weeks);
		var full = weeks.Where(w => w.Days == 7 && !IsEmpty(w)).ToList();
		var baseline = full.Count == 0 ? [] : full.Where(w => w.WeekStart < full[^1].WeekStart).TakeLast(4).ToList();
		return (full, baseline);
	}

	/// <summary>Whether the week came back with nothing in it: no day with data, no run, strength or swim session and no body value — the review strip's rule (src/Autonomics/ClientApp/src/summary/weeklyCharts.ts). The weekly digest skips these weeks for W and the baseline; M6.80 strips them from the /api/weekly baseline too.</summary>
	/// <param name="week">The weekly rollup.</param>
	/// <returns>True when the week has no day with data, no session and no body value.</returns>
	public static bool IsEmpty(WeeklyRollupDto week)
	{
		ArgumentNullException.ThrowIfNull(week);
		return week.DaysWithData == 0
		&& week.Training.RunSessions == 0
		&& week.Training.StrengthSessions == 0
		&& week.Training.SwimSessions == 0
		&& week.Body.WeightKg is null
		&& week.Body.Bmi is null
		&& week.Body.BodyFatPercent is null
		&& week.Body.FatFreeKg is null
		&& week.Body.SubcutaneousFatPercent is null
		&& week.Body.VisceralFat is null
		&& week.Body.BodyWaterPercent is null
		&& week.Body.SkeletalMusclePercent is null
		&& week.Body.MuscleMassKg is null
		&& week.Body.BoneMassKg is null
		&& week.Body.ProteinPercent is null
		&& week.Body.BmrKcal is null
		&& week.Body.MetabolicAge is null
		&& week.Body.NeckCm is null
		&& week.Body.ShoulderCm is null
		&& week.Body.ChestCm is null
		&& week.Body.WaistCm is null
		&& week.Body.AbdomenCm is null
		&& week.Body.HipCm is null
		&& week.Body.BicepsLeftCm is null
		&& week.Body.BicepsRightCm is null
		&& week.Body.ThighLeftCm is null
		&& week.Body.ThighRightCm is null
		&& week.Body.CalfLeftCm is null
		&& week.Body.CalfRightCm is null
		&& week.Body.WaistHipRatio is null;
	}

	/// <summary>Computes every week that overlaps an inclusive range, oldest first, including weeks without any row.</summary>
	/// <param name="from">The first day.</param>
	/// <param name="to">The last day.</param>
	/// <param name="wellness">The <c>daily_wellness</c> rows.</param>
	/// <param name="activities">The activities.</param>
	/// <param name="body">The body readings.</param>
	/// <param name="runs">The runs of the range; their <c>longZ2</c> group feeds the digest.</param>
	/// <param name="settings">The run-classification settings whose route rules split the long runs and whose Z2 ceilings judge them; the defaults when null.</param>
	/// <param name="targets">The weekly template the adherence scores against; the defaults when null.</param>
	/// <param name="today">The local today; a week is scored only when it is complete and ends before it, else its adherence is null.</param>
	/// <returns>The weekly rollups with the digest.</returns>
	public static WeeklyResponse Calculate(DateOnly from, DateOnly to, IEnumerable<WellnessDay> wellness, IEnumerable<ActivityFacts> activities, IEnumerable<BodyReading> body, IEnumerable<RunFacts> runs, RunClassificationSettings? settings = null, TargetSettings? targets = null, DateOnly? today = null)
	{
		ArgumentNullException.ThrowIfNull(wellness);
		ArgumentNullException.ThrowIfNull(activities);
		ArgumentNullException.ThrowIfNull(body);
		ArgumentNullException.ThrowIfNull(runs);
		targets ??= new TargetSettings();
		var reference = today ?? DateOnly.FromDateTime(DateTime.Today);
		var wellnessRows = wellness.ToList();
		var activityRows = activities.ToList();
		var bodyRows = body.OrderBy(b => b.MeasuredLocal).ThenBy(b => b.Seq).ToList();

		// One classification pass feeds the digest and the template: the long-Z2 compliance flag is M4.56's single source of truth.
		var groups = RunComparisons.Calculate(from, to, runs, settings).Groups;
		var longSessions = groups.Where(g => g.WorkoutType == WorkoutType.LongZ2).SelectMany(g => g.Sessions).ToList();
		var qualitySessions = groups.Where(g => g.WorkoutType is WorkoutType.Threshold or WorkoutType.Intervals).SelectMany(g => g.Sessions).ToList();

		var weeks = new List<WeeklyRollupDto>();
		var nightlySleep = new Dictionary<DateOnly, decimal?>();
		for (var monday = WeekStart(from); monday <= to; monday = monday.AddDays(7))
		{
			var first = monday < from ? from : monday;
			var last = to.DayNumber - monday.DayNumber < 6 ? to : monday.AddDays(6);
			var days = wellnessRows.Where(d => d.Date >= first && d.Date <= last).ToList();
			var training = TrainingRollup.Of([.. activityRows.Where(a => a.Date >= first && a.Date <= last)]);
			weeks.Add(new WeeklyRollupDto
			{
				WeekStart = monday,
				From = first,
				To = last,
				Days = last.DayNumber - first.DayNumber + 1,
				DaysWithData = days.Count,
				Wellness = Wellness(days),
				Training = training,

				// Only a complete week that ended before today is scored; a clipped or current week is in progress, never a missed template.
				Adherence = last.DayNumber - first.DayNumber + 1 == 7 && last < reference ? Adherence(first, last, training, longSessions, qualitySessions, targets) : null,
				Body = Body([.. bodyRows.Where(b => b.Date >= first && b.Date <= last)]),
			});

			nightlySleep[monday] = NightlySleep(days);
			if (DateOnly.MaxValue.DayNumber - monday.DayNumber < 7)
			{
				break;
			}
		}

		// Every long Z2 group pools into the digest (M4.67): the digest compares routes together, so a split must drop no run.
		var (digestWeekStart, digest) = WeeklyDigest.Calculate(weeks, longSessions);
		return new WeeklyResponse { From = from, To = to, Weeks = weeks, DigestWeekStart = digestWeekStart, Digest = digest, Review = WeeklyReview.Calculate(weeks, nightlySleep) };
	}

	// A long run over a Z2 ceiling counts as a long run but never as a compliant one; base-recovery runs and rest days feed no slot.
	private static WeeklyAdherenceDto Adherence(DateOnly first, DateOnly last, WeeklyTrainingDto training, List<RunComparisonSessionDto> longSessions, List<RunComparisonSessionDto> qualitySessions, TargetSettings targets)
	{
		var quality = qualitySessions.Count(s => s.Date >= first && s.Date <= last);
		var longRuns = longSessions.Count(s => s.Date >= first && s.Date <= last);
		var compliant = longSessions.Count(s => s.Date >= first && s.Date <= last && s.Z2ComplianceFlag is null);
		var strength = training.StrengthSessions;
		var qualitySlot = targets.PlannedQualityRunsPerWeek > 0;
		var longSlot = targets.PlannedLongRunsPerWeek > 0;
		var strengthSlot = targets.PlannedStrengthSessionsMin > 0;
		return new WeeklyAdherenceDto
		{
			QualityRuns = quality,
			PlannedQualityRuns = targets.PlannedQualityRunsPerWeek,
			LongRuns = longRuns,
			CompliantLongRuns = compliant,
			PlannedLongRuns = targets.PlannedLongRunsPerWeek,
			StrengthSessions = strength,
			PlannedStrengthMin = targets.PlannedStrengthSessionsMin,
			PlannedStrengthSessions = targets.PlannedStrengthSessionsPerWeek,
			SlotsMet = (qualitySlot && quality >= targets.PlannedQualityRunsPerWeek ? 1 : 0)
				+ (longSlot && compliant >= targets.PlannedLongRunsPerWeek ? 1 : 0)
				+ (strengthSlot && strength >= targets.PlannedStrengthSessionsMin ? 1 : 0),
			SlotsTotal = (qualitySlot ? 1 : 0) + (longSlot ? 1 : 0) + (strengthSlot ? 1 : 0),
		};
	}

	/// <summary>The nightly sleep of a week: its <c>SleepS</c> sum over the nights that have sleep, over the count of those nights (never over <c>DaysWithData</c>); null when no night has sleep. Unrounded; the review rounds it.</summary>
	private static decimal? NightlySleep(List<WellnessDay> days)
	{
		var nights = days.Select(d => d.SleepS).OfType<decimal>().ToList();
		return nights.Count == 0 ? null : nights.Sum() / nights.Count;
	}

	private static WeeklyWellnessDto Wellness(List<WellnessDay> days) => new()
	{
		RestingHrBpm = Rounding.Mean(days, d => d.RestingHrBpm),
		HrvLastNightMs = Rounding.Mean(days, d => d.HrvLastNightMs),
		StressAvg = Rounding.Mean(days, d => d.StressAvg),
		SleepScore = Rounding.Mean(days, d => d.SleepScore),
		ReadinessScore = Rounding.Mean(days, d => d.ReadinessScore),
		BodyBatteryCharged = Rounding.Mean(days, d => d.BodyBatteryCharged),
		BodyBatteryDrained = Rounding.Mean(days, d => d.BodyBatteryDrained),
		LoadAerobicLow = Rounding.Mean(days, d => d.LoadAerobicLow),
		LoadAerobicHigh = Rounding.Mean(days, d => d.LoadAerobicHigh),
		LoadAnaerobic = Rounding.Mean(days, d => d.LoadAnaerobic),
		Steps = Rounding.Sum(days, d => d.Steps),
		ActiveKcal = Rounding.Sum(days, d => d.ActiveKcal),
		VigorousMinutes = Rounding.Sum(days, d => d.VigorousMinutes),
		SleepS = Rounding.Sum(days, d => d.SleepS),
		Vo2Max = days.OrderBy(d => d.Date).Select(d => d.Vo2Max).OfType<decimal>().Cast<decimal?>().LastOrDefault(),
	};

	// The readings arrive ordered by time then seq; each column takes its own last value.
	private static WeeklyBodyDto Body(List<BodyReading> readings) => new()
	{
		WeightKg = Last(readings, v => v.WeightKg),
		Bmi = Last(readings, v => v.Bmi),
		BodyFatPercent = Last(readings, v => v.BodyFatPercent),
		FatFreeKg = Last(readings, v => v.FatFreeKg),
		SubcutaneousFatPercent = Last(readings, v => v.SubcutaneousFatPercent),
		VisceralFat = Last(readings, v => v.VisceralFat),
		BodyWaterPercent = Last(readings, v => v.BodyWaterPercent),
		SkeletalMusclePercent = Last(readings, v => v.SkeletalMusclePercent),
		MuscleMassKg = Last(readings, v => v.MuscleMassKg),
		BoneMassKg = Last(readings, v => v.BoneMassKg),
		ProteinPercent = Last(readings, v => v.ProteinPercent),
		BmrKcal = Last(readings, v => v.BmrKcal),
		MetabolicAge = Last(readings, v => v.MetabolicAge),
		NeckCm = Last(readings, v => v.NeckCm),
		ShoulderCm = Last(readings, v => v.ShoulderCm),
		ChestCm = Last(readings, v => v.ChestCm),
		WaistCm = Last(readings, v => v.WaistCm),
		AbdomenCm = Last(readings, v => v.AbdomenCm),
		HipCm = Last(readings, v => v.HipCm),
		BicepsLeftCm = Last(readings, v => v.BicepsLeftCm),
		BicepsRightCm = Last(readings, v => v.BicepsRightCm),
		ThighLeftCm = Last(readings, v => v.ThighLeftCm),
		ThighRightCm = Last(readings, v => v.ThighRightCm),
		CalfLeftCm = Last(readings, v => v.CalfLeftCm),
		CalfRightCm = Last(readings, v => v.CalfRightCm),
		WaistHipRatio = Last(readings, v => v.WaistHipRatio),
	};

	private static decimal? Last(List<BodyReading> readings, Func<WeeklyBodyDto, decimal?> select) =>
		readings.Select(r => select(r.Values)).OfType<decimal>().Cast<decimal?>().LastOrDefault();
}
