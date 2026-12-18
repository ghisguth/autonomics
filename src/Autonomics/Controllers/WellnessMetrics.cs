using System;
using System.Collections.Generic;
using System.Linq;

using Autonomics.Models;

namespace Autonomics.Controllers;

/// <summary>The <c>metrics</c> keys of <c>GET /api/wellness</c>: the camelCase names of the <see cref="DailyWellnessDto"/> members except the date.</summary>
internal static class WellnessMetrics
{
	/// <summary>Gets every selectable key, sorted ordinally.</summary>
	public static IReadOnlyList<string> Keys { get; } = [.. typeof(DailyWellnessDto).GetProperties()
		.Select(p => char.ToLowerInvariant(p.Name[0]) + p.Name[1..])
		.Where(name => !string.Equals(name, "date", StringComparison.Ordinal))
		.Order(StringComparer.Ordinal)];

	/// <summary>Splits the raw <c>metrics</c> values (repeated and/or comma separated) into the valid keys and the unknown ones.</summary>
	/// <param name="raw">The raw query values.</param>
	/// <returns>The distinct valid keys sorted ordinally (every key when no value names anything), and the distinct unknown tokens in order of appearance.</returns>
	public static (IReadOnlyList<string> Selected, IReadOnlyList<string> Unknown) Parse(IEnumerable<string?> raw)
	{
		ArgumentNullException.ThrowIfNull(raw);
		var tokens = raw.OfType<string>().SelectMany(value => value.Split(',')).Where(token => token.Length > 0).Distinct(StringComparer.Ordinal).ToList();
		if (tokens.Count == 0)
		{
			return (Keys, []);
		}

		var known = new HashSet<string>(Keys, StringComparer.Ordinal);
		return ([.. tokens.Where(known.Contains).Order(StringComparer.Ordinal)], [.. tokens.Where(token => !known.Contains(token))]);
	}

	/// <summary>Copies a day keeping only the selected members; the others are <see langword="null"/>.</summary>
	/// <param name="day">The full day.</param>
	/// <param name="selected">The selected keys.</param>
	/// <returns>The reduced day.</returns>
	public static DailyWellnessDto Select(DailyWellnessDto day, IReadOnlySet<string> selected)
	{
		ArgumentNullException.ThrowIfNull(day);
		ArgumentNullException.ThrowIfNull(selected);
		return new DailyWellnessDto
		{
			Date = day.Date,
			BpSystolic = Pick(selected, "bpSystolic", day.BpSystolic),
			BpDiastolic = Pick(selected, "bpDiastolic", day.BpDiastolic),
			RestingHrBpm = Pick(selected, "restingHrBpm", day.RestingHrBpm),
			MaxHrBpm = Pick(selected, "maxHrBpm", day.MaxHrBpm),
			Spo2AvgPercent = Pick(selected, "spo2AvgPercent", day.Spo2AvgPercent),
			Spo2LowestPercent = Pick(selected, "spo2LowestPercent", day.Spo2LowestPercent),
			Spo2SleepAvgPercent = Pick(selected, "spo2SleepAvgPercent", day.Spo2SleepAvgPercent),
			RespirationWakingAvg = Pick(selected, "respirationWakingAvg", day.RespirationWakingAvg),
			RespirationSleepAvg = Pick(selected, "respirationSleepAvg", day.RespirationSleepAvg),
			ReadinessScore = Pick(selected, "readinessScore", day.ReadinessScore),
			RecoveryTimeH = Pick(selected, "recoveryTimeH", day.RecoveryTimeH),
			HrvLastNightMs = Pick(selected, "hrvLastNightMs", day.HrvLastNightMs),
			Hrv7dAvgMs = Pick(selected, "hrv7dAvgMs", day.Hrv7dAvgMs),
			HrvStatus = selected.Contains("hrvStatus") ? day.HrvStatus : null,
			HrvBaselineLowUpperMs = Pick(selected, "hrvBaselineLowUpperMs", day.HrvBaselineLowUpperMs),
			HrvBaselineBalancedLowMs = Pick(selected, "hrvBaselineBalancedLowMs", day.HrvBaselineBalancedLowMs),
			HrvBaselineBalancedUpperMs = Pick(selected, "hrvBaselineBalancedUpperMs", day.HrvBaselineBalancedUpperMs),
			SleepScore = Pick(selected, "sleepScore", day.SleepScore),
			SleepS = Pick(selected, "sleepS", day.SleepS),
			SleepDeepPercent = Pick(selected, "sleepDeepPercent", day.SleepDeepPercent),
			SleepRemPercent = Pick(selected, "sleepRemPercent", day.SleepRemPercent),
			SleepStressAvg = Pick(selected, "sleepStressAvg", day.SleepStressAvg),
			StressAvg = Pick(selected, "stressAvg", day.StressAvg),
			BodyBatteryCharged = Pick(selected, "bodyBatteryCharged", day.BodyBatteryCharged),
			BodyBatteryDrained = Pick(selected, "bodyBatteryDrained", day.BodyBatteryDrained),
			Vo2Max = Pick(selected, "vo2Max", day.Vo2Max),
			FitnessAge = Pick(selected, "fitnessAge", day.FitnessAge),
			HeatAcclimationPercent = Pick(selected, "heatAcclimationPercent", day.HeatAcclimationPercent),
			AltitudeAcclimationPercent = Pick(selected, "altitudeAcclimationPercent", day.AltitudeAcclimationPercent),
			LoadAerobicLow = Pick(selected, "loadAerobicLow", day.LoadAerobicLow),
			LoadAerobicHigh = Pick(selected, "loadAerobicHigh", day.LoadAerobicHigh),
			LoadAnaerobic = Pick(selected, "loadAnaerobic", day.LoadAnaerobic),
			LoadAerobicLowTargetMin = Pick(selected, "loadAerobicLowTargetMin", day.LoadAerobicLowTargetMin),
			LoadAerobicLowTargetMax = Pick(selected, "loadAerobicLowTargetMax", day.LoadAerobicLowTargetMax),
			LoadAerobicHighTargetMin = Pick(selected, "loadAerobicHighTargetMin", day.LoadAerobicHighTargetMin),
			LoadAerobicHighTargetMax = Pick(selected, "loadAerobicHighTargetMax", day.LoadAerobicHighTargetMax),
			LoadAnaerobicTargetMin = Pick(selected, "loadAnaerobicTargetMin", day.LoadAnaerobicTargetMin),
			LoadAnaerobicTargetMax = Pick(selected, "loadAnaerobicTargetMax", day.LoadAnaerobicTargetMax),
			LoadBalanceFeedback = selected.Contains("loadBalanceFeedback") ? day.LoadBalanceFeedback : null,
			Acwr = Pick(selected, "acwr", day.Acwr),
			AcuteLoad = Pick(selected, "acuteLoad", day.AcuteLoad),
			ChronicLoad = Pick(selected, "chronicLoad", day.ChronicLoad),
			AcuteLoadOptimalMin = Pick(selected, "acuteLoadOptimalMin", day.AcuteLoadOptimalMin),
			AcuteLoadOptimalMax = Pick(selected, "acuteLoadOptimalMax", day.AcuteLoadOptimalMax),
			AcwrStatus = selected.Contains("acwrStatus") ? day.AcwrStatus : null,
			TrainingStatus = Pick(selected, "trainingStatus", day.TrainingStatus),
			FitnessTrend = Pick(selected, "fitnessTrend", day.FitnessTrend),
			Steps = Pick(selected, "steps", day.Steps),
			StepGoal = Pick(selected, "stepGoal", day.StepGoal),
			VigorousMinutes = Pick(selected, "vigorousMinutes", day.VigorousMinutes),
			ActiveKcal = Pick(selected, "activeKcal", day.ActiveKcal),
			BmrKcal = Pick(selected, "bmrKcal", day.BmrKcal),
			HydrationMl = Pick(selected, "hydrationMl", day.HydrationMl),
			SweatLossMl = Pick(selected, "sweatLossMl", day.SweatLossMl),
		};
	}

	private static T? Pick<T>(IReadOnlySet<string> selected, string key, T? value)
		where T : struct => selected.Contains(key) ? value : null;
}
