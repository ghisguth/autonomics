using System;

namespace Autonomics.Storage.Entities;

/// <summary>A row of <c>daily_wellness</c>: one local day projected from <c>garmin_daily_raw</c> (DATA-MODEL.md §4). Every value column is <see langword="null"/> when the day has no data for it.</summary>
public sealed class DailyWellnessEntity
{
	/// <summary>Gets or sets the local calendar day (primary key).</summary>
	public DateOnly Date { get; set; }

	/// <summary>Gets or sets the systolic blood pressure, mmHg.</summary>
	public int? BpSystolic { get; set; }

	/// <summary>Gets or sets the diastolic blood pressure, mmHg.</summary>
	public int? BpDiastolic { get; set; }

	/// <summary>Gets or sets the resting heart rate.</summary>
	public int? RestingHrBpm { get; set; }

	/// <summary>Gets or sets the highest heart rate of the day.</summary>
	public int? MaxHrBpm { get; set; }

	/// <summary>Gets or sets the average blood oxygen saturation.</summary>
	public decimal? Spo2AvgPercent { get; set; }

	/// <summary>Gets or sets the lowest blood oxygen saturation.</summary>
	public int? Spo2LowestPercent { get; set; }

	/// <summary>Gets or sets the average blood oxygen saturation during sleep.</summary>
	public decimal? Spo2SleepAvgPercent { get; set; }

	/// <summary>Gets or sets the average waking respiration, breaths per minute.</summary>
	public decimal? RespirationWakingAvg { get; set; }

	/// <summary>Gets or sets the average sleeping respiration, breaths per minute.</summary>
	public decimal? RespirationSleepAvg { get; set; }

	/// <summary>Gets or sets the training readiness score of the newest entry.</summary>
	public int? ReadinessScore { get; set; }

	/// <summary>Gets or sets the recovery time in hours, to one decimal (Garmin reports minutes).</summary>
	public decimal? RecoveryTimeH { get; set; }

	/// <summary>Gets or sets the last night's average HRV, milliseconds.</summary>
	public int? HrvLastNightMs { get; set; }

	/// <summary>Gets or sets the weekly average HRV, milliseconds.</summary>
	public int? Hrv7dAvgMs { get; set; }

	/// <summary>Gets or sets the Garmin's HRV status text.</summary>
	public string? HrvStatus { get; set; }

	/// <summary>Gets or sets the upper end of the HRV baseline's low band, milliseconds.</summary>
	public int? HrvBaselineLowUpperMs { get; set; }

	/// <summary>Gets or sets the lower end of the HRV baseline's balanced band, milliseconds.</summary>
	public int? HrvBaselineBalancedLowMs { get; set; }

	/// <summary>Gets or sets the upper end of the HRV baseline's balanced band, milliseconds.</summary>
	public int? HrvBaselineBalancedUpperMs { get; set; }

	/// <summary>Gets or sets the overall sleep score.</summary>
	public int? SleepScore { get; set; }

	/// <summary>Gets or sets the sleep duration, seconds.</summary>
	public int? SleepS { get; set; }

	/// <summary>Gets or sets the deep sleep score value.</summary>
	public int? SleepDeepPercent { get; set; }

	/// <summary>Gets or sets the REM sleep score value.</summary>
	public int? SleepRemPercent { get; set; }

	/// <summary>Gets or sets the average stress while asleep.</summary>
	public decimal? SleepStressAvg { get; set; }

	/// <summary>Gets or sets the average stress level.</summary>
	public int? StressAvg { get; set; }

	/// <summary>Gets or sets the body battery charged.</summary>
	public int? BodyBatteryCharged { get; set; }

	/// <summary>Gets or sets the body battery drained.</summary>
	public int? BodyBatteryDrained { get; set; }

	/// <summary>Gets or sets the precise VO2 max, to one decimal.</summary>
	public decimal? Vo2Max { get; set; }

	/// <summary>Gets or sets the fitness age, to one decimal.</summary>
	public decimal? FitnessAge { get; set; }

	/// <summary>Gets or sets the heat acclimation.</summary>
	public int? HeatAcclimationPercent { get; set; }

	/// <summary>Gets or sets the altitude acclimation.</summary>
	public int? AltitudeAcclimationPercent { get; set; }

	/// <summary>Gets or sets the monthly low aerobic load of the training device.</summary>
	public decimal? LoadAerobicLow { get; set; }

	/// <summary>Gets or sets the monthly high aerobic load of the training device.</summary>
	public decimal? LoadAerobicHigh { get; set; }

	/// <summary>Gets or sets the monthly anaerobic load of the training device.</summary>
	public decimal? LoadAnaerobic { get; set; }

	/// <summary>Gets or sets the lower bound of the monthly low aerobic load target.</summary>
	public decimal? LoadAerobicLowTargetMin { get; set; }

	/// <summary>Gets or sets the upper bound of the monthly low aerobic load target.</summary>
	public decimal? LoadAerobicLowTargetMax { get; set; }

	/// <summary>Gets or sets the lower bound of the monthly high aerobic load target.</summary>
	public decimal? LoadAerobicHighTargetMin { get; set; }

	/// <summary>Gets or sets the upper bound of the monthly high aerobic load target.</summary>
	public decimal? LoadAerobicHighTargetMax { get; set; }

	/// <summary>Gets or sets the lower bound of the monthly anaerobic load target.</summary>
	public decimal? LoadAnaerobicTargetMin { get; set; }

	/// <summary>Gets or sets the upper bound of the monthly anaerobic load target.</summary>
	public decimal? LoadAnaerobicTargetMax { get; set; }

	/// <summary>Gets or sets the Garmin's load balance feedback code, as delivered.</summary>
	public string? LoadBalanceFeedback { get; set; }

	/// <summary>Gets or sets the acute to chronic workload ratio of the training device.</summary>
	public decimal? Acwr { get; set; }

	/// <summary>Gets or sets the acute training load.</summary>
	public decimal? AcuteLoad { get; set; }

	/// <summary>Gets or sets the chronic training load.</summary>
	public decimal? ChronicLoad { get; set; }

	/// <summary>Gets or sets the lower bound of the optimal acute load band.</summary>
	public decimal? AcuteLoadOptimalMin { get; set; }

	/// <summary>Gets or sets the upper bound of the optimal acute load band.</summary>
	public decimal? AcuteLoadOptimalMax { get; set; }

	/// <summary>Gets or sets the Garmin's acute to chronic workload status code, as delivered.</summary>
	public string? AcwrStatus { get; set; }

	/// <summary>Gets or sets the Garmin training status code (0 to 9).</summary>
	public int? TrainingStatus { get; set; }

	/// <summary>Gets or sets the Garmin fitness trend code (1 to 3).</summary>
	public int? FitnessTrend { get; set; }

	/// <summary>Gets or sets the the device the training-status values were read from.</summary>
	public long? TrainingDeviceId { get; set; }

	/// <summary>Gets or sets the total steps.</summary>
	public int? Steps { get; set; }

	/// <summary>Gets or sets Garmin's step goal for the day.</summary>
	public int? StepGoal { get; set; }

	/// <summary>Gets or sets the vigorous intensity minutes.</summary>
	public int? VigorousMinutes { get; set; }

	/// <summary>Gets or sets the active energy, kcal.</summary>
	public decimal? ActiveKcal { get; set; }

	/// <summary>Gets or sets the basal energy, kcal.</summary>
	public decimal? BmrKcal { get; set; }

	/// <summary>Gets or sets the logged hydration, millilitres.</summary>
	public decimal? HydrationMl { get; set; }

	/// <summary>Gets or sets the estimated sweat loss, millilitres.</summary>
	public decimal? SweatLossMl { get; set; }

	/// <summary>Gets or sets the raw endpoints that had a row for the day, sorted ordinally.</summary>
	public required string[] SourceEndpoints { get; set; }

	/// <summary>Gets or sets the version of the projector that produced the row.</summary>
	public int ProjectorVersion { get; set; }

	/// <summary>Gets or sets when the row was projected (UTC, offset zero); the only column that differs between two runs over the same raw data.</summary>
	public DateTimeOffset ProjectedAt { get; set; }
}
