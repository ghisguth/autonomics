using System;
using System.Collections.Generic;

namespace Autonomics.Analytics.Projections;

/// <summary>One projected day of <c>daily_wellness</c> (ANALYTICS.md §1). Every value is <see langword="null"/> when the raw day does not carry it.</summary>
public sealed record DailyWellnessRow
{
	/// <summary>Gets the local calendar day.</summary>
	public required DateOnly Date { get; init; }

	/// <summary>Gets the systolic blood pressure, mmHg.</summary>
	public int? BpSystolic { get; init; }

	/// <summary>Gets the diastolic blood pressure, mmHg.</summary>
	public int? BpDiastolic { get; init; }

	/// <summary>Gets the resting heart rate.</summary>
	public int? RestingHrBpm { get; init; }

	/// <summary>Gets the highest heart rate of the day.</summary>
	public int? MaxHrBpm { get; init; }

	/// <summary>Gets the average blood oxygen saturation.</summary>
	public decimal? Spo2AvgPercent { get; init; }

	/// <summary>Gets the lowest blood oxygen saturation.</summary>
	public int? Spo2LowestPercent { get; init; }

	/// <summary>Gets the average blood oxygen saturation during sleep.</summary>
	public decimal? Spo2SleepAvgPercent { get; init; }

	/// <summary>Gets the average waking respiration, breaths per minute.</summary>
	public decimal? RespirationWakingAvg { get; init; }

	/// <summary>Gets the average sleeping respiration, breaths per minute.</summary>
	public decimal? RespirationSleepAvg { get; init; }

	/// <summary>Gets the training readiness score of the newest entry.</summary>
	public int? ReadinessScore { get; init; }

	/// <summary>Gets the recovery time in hours, to one decimal (Garmin reports minutes).</summary>
	public decimal? RecoveryTimeH { get; init; }

	/// <summary>Gets the last night's average HRV, milliseconds.</summary>
	public int? HrvLastNightMs { get; init; }

	/// <summary>Gets the weekly average HRV, milliseconds.</summary>
	public int? Hrv7dAvgMs { get; init; }

	/// <summary>Gets the Garmin's HRV status text.</summary>
	public string? HrvStatus { get; init; }

	/// <summary>Gets the upper end of the HRV baseline's low band, milliseconds.</summary>
	public int? HrvBaselineLowUpperMs { get; init; }

	/// <summary>Gets the lower end of the HRV baseline's balanced band, milliseconds.</summary>
	public int? HrvBaselineBalancedLowMs { get; init; }

	/// <summary>Gets the upper end of the HRV baseline's balanced band, milliseconds.</summary>
	public int? HrvBaselineBalancedUpperMs { get; init; }

	/// <summary>Gets the overall sleep score.</summary>
	public int? SleepScore { get; init; }

	/// <summary>Gets the sleep duration, seconds.</summary>
	public int? SleepS { get; init; }

	/// <summary>Gets the deep sleep score value.</summary>
	public int? SleepDeepPercent { get; init; }

	/// <summary>Gets the REM sleep score value.</summary>
	public int? SleepRemPercent { get; init; }

	/// <summary>Gets the average stress while asleep.</summary>
	public decimal? SleepStressAvg { get; init; }

	/// <summary>Gets the average stress level.</summary>
	public int? StressAvg { get; init; }

	/// <summary>Gets the body battery charged.</summary>
	public int? BodyBatteryCharged { get; init; }

	/// <summary>Gets the body battery drained.</summary>
	public int? BodyBatteryDrained { get; init; }

	/// <summary>Gets the precise VO2 max, to one decimal.</summary>
	public decimal? Vo2Max { get; init; }

	/// <summary>Gets the fitness age, to one decimal.</summary>
	public decimal? FitnessAge { get; init; }

	/// <summary>Gets the heat acclimation.</summary>
	public int? HeatAcclimationPercent { get; init; }

	/// <summary>Gets the altitude acclimation.</summary>
	public int? AltitudeAcclimationPercent { get; init; }

	/// <summary>Gets the monthly low aerobic load of the training device.</summary>
	public decimal? LoadAerobicLow { get; init; }

	/// <summary>Gets the monthly high aerobic load of the training device.</summary>
	public decimal? LoadAerobicHigh { get; init; }

	/// <summary>Gets the monthly anaerobic load of the training device.</summary>
	public decimal? LoadAnaerobic { get; init; }

	/// <summary>Gets the lower bound of the monthly low aerobic load target.</summary>
	public decimal? LoadAerobicLowTargetMin { get; init; }

	/// <summary>Gets the upper bound of the monthly low aerobic load target.</summary>
	public decimal? LoadAerobicLowTargetMax { get; init; }

	/// <summary>Gets the lower bound of the monthly high aerobic load target.</summary>
	public decimal? LoadAerobicHighTargetMin { get; init; }

	/// <summary>Gets the upper bound of the monthly high aerobic load target.</summary>
	public decimal? LoadAerobicHighTargetMax { get; init; }

	/// <summary>Gets the lower bound of the monthly anaerobic load target.</summary>
	public decimal? LoadAnaerobicTargetMin { get; init; }

	/// <summary>Gets the upper bound of the monthly anaerobic load target.</summary>
	public decimal? LoadAnaerobicTargetMax { get; init; }

	/// <summary>Gets the Garmin's load balance feedback code, as delivered.</summary>
	public string? LoadBalanceFeedback { get; init; }

	/// <summary>Gets the acute training load.</summary>
	public decimal? AcuteLoad { get; init; }

	/// <summary>Gets the chronic training load.</summary>
	public decimal? ChronicLoad { get; init; }

	/// <summary>Gets the lower bound of the optimal acute load band.</summary>
	public decimal? AcuteLoadOptimalMin { get; init; }

	/// <summary>Gets the upper bound of the optimal acute load band.</summary>
	public decimal? AcuteLoadOptimalMax { get; init; }

	/// <summary>Gets the Garmin's acute to chronic workload status code, as delivered.</summary>
	public string? AcwrStatus { get; init; }

	/// <summary>Gets the acute to chronic workload ratio of the training device.</summary>
	public decimal? Acwr { get; init; }

	/// <summary>Gets the Garmin training status code (0 to 9).</summary>
	public int? TrainingStatus { get; init; }

	/// <summary>Gets the Garmin fitness trend code (1 to 3).</summary>
	public int? FitnessTrend { get; init; }

	/// <summary>Gets the the device the training-status values were read from.</summary>
	public long? TrainingDeviceId { get; init; }

	/// <summary>Gets the total steps.</summary>
	public int? Steps { get; init; }

	/// <summary>Gets Garmin's step goal for the day.</summary>
	public int? StepGoal { get; init; }

	/// <summary>Gets the vigorous intensity minutes.</summary>
	public int? VigorousMinutes { get; init; }

	/// <summary>Gets the active energy, kcal.</summary>
	public decimal? ActiveKcal { get; init; }

	/// <summary>Gets the basal energy, kcal.</summary>
	public decimal? BmrKcal { get; init; }

	/// <summary>Gets the logged hydration, millilitres.</summary>
	public decimal? HydrationMl { get; init; }

	/// <summary>Gets the estimated sweat loss, millilitres.</summary>
	public decimal? SweatLossMl { get; init; }

	/// <summary>Gets the raw endpoints that had a row for the day, sorted ordinally.</summary>
	public required IReadOnlyList<string> SourceEndpoints { get; init; }

	/// <summary>Gets the version of the projector that produced the row.</summary>
	public required int ProjectorVersion { get; init; }
}
