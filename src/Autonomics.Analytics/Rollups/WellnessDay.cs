using System;

namespace Autonomics.Analytics.Rollups;

/// <summary>The <c>daily_wellness</c> values a rollup reads for one day; <see langword="null"/> is a missing value.</summary>
public sealed class WellnessDay
{
	/// <summary>Gets the local day.</summary>
	public required DateOnly Date { get; init; }

	/// <summary>Gets the resting heart rate in bpm.</summary>
	public decimal? RestingHrBpm { get; init; }

	/// <summary>Gets the last-night HRV in ms.</summary>
	public decimal? HrvLastNightMs { get; init; }

	/// <summary>Gets the average stress.</summary>
	public decimal? StressAvg { get; init; }

	/// <summary>Gets the sleep score.</summary>
	public decimal? SleepScore { get; init; }

	/// <summary>Gets the readiness score.</summary>
	public decimal? ReadinessScore { get; init; }

	/// <summary>Gets the body battery charged.</summary>
	public decimal? BodyBatteryCharged { get; init; }

	/// <summary>Gets the body battery drained.</summary>
	public decimal? BodyBatteryDrained { get; init; }

	/// <summary>Gets the low aerobic load.</summary>
	public decimal? LoadAerobicLow { get; init; }

	/// <summary>Gets the high aerobic load.</summary>
	public decimal? LoadAerobicHigh { get; init; }

	/// <summary>Gets the anaerobic load.</summary>
	public decimal? LoadAnaerobic { get; init; }

	/// <summary>Gets the steps.</summary>
	public decimal? Steps { get; init; }

	/// <summary>Gets the active kcal.</summary>
	public decimal? ActiveKcal { get; init; }

	/// <summary>Gets the vigorous minutes.</summary>
	public decimal? VigorousMinutes { get; init; }

	/// <summary>Gets the sleep seconds.</summary>
	public decimal? SleepS { get; init; }

	/// <summary>Gets the VO2 max.</summary>
	public decimal? Vo2Max { get; init; }

	/// <summary>Gets the acute:chronic workload ratio.</summary>
	public decimal? Acwr { get; init; }
}
