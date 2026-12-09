namespace Autonomics.Models;

/// <summary>The daily wellness aggregates of a week; each is null when no day of the week has the value.</summary>
public sealed class WeeklyWellnessDto
{
	/// <summary>Gets the mean resting heart rate in bpm (1 decimal).</summary>
	public decimal? RestingHrBpm { get; init; }

	/// <summary>Gets the mean last-night HRV in ms (1 decimal).</summary>
	public decimal? HrvLastNightMs { get; init; }

	/// <summary>Gets the mean stress (1 decimal).</summary>
	public decimal? StressAvg { get; init; }

	/// <summary>Gets the mean sleep score (1 decimal).</summary>
	public decimal? SleepScore { get; init; }

	/// <summary>Gets the mean readiness score (1 decimal).</summary>
	public decimal? ReadinessScore { get; init; }

	/// <summary>Gets the mean body battery charged (1 decimal).</summary>
	public decimal? BodyBatteryCharged { get; init; }

	/// <summary>Gets the mean body battery drained (1 decimal).</summary>
	public decimal? BodyBatteryDrained { get; init; }

	/// <summary>Gets the mean low aerobic load (1 decimal).</summary>
	public decimal? LoadAerobicLow { get; init; }

	/// <summary>Gets the mean high aerobic load (1 decimal).</summary>
	public decimal? LoadAerobicHigh { get; init; }

	/// <summary>Gets the mean anaerobic load (1 decimal).</summary>
	public decimal? LoadAnaerobic { get; init; }

	/// <summary>Gets the step sum.</summary>
	public decimal? Steps { get; init; }

	/// <summary>Gets the active kcal sum (whole).</summary>
	public decimal? ActiveKcal { get; init; }

	/// <summary>Gets the vigorous minutes sum.</summary>
	public decimal? VigorousMinutes { get; init; }

	/// <summary>Gets the sleep seconds sum.</summary>
	public decimal? SleepS { get; init; }

	/// <summary>Gets the last non-missing VO2 max of the week.</summary>
	public decimal? Vo2Max { get; init; }
}
