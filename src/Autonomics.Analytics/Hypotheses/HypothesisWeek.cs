using System;

namespace Autonomics.Analytics.Hypotheses;

/// <summary>One Monday-Sunday week the hypothesis engine reads; <see langword="null"/> is a missing value.</summary>
public sealed class HypothesisWeek
{
	/// <summary>Gets the local Monday that starts the week.</summary>
	public required DateOnly WeekStart { get; init; }

	/// <summary>Gets the VO2 max: the value of the latest day of the week that has one.</summary>
	public double? Vo2Max { get; init; }

	/// <summary>Gets the resting heart rate in bpm: the mean of the days that have one.</summary>
	public double? RestingHrBpm { get; init; }

	/// <summary>Gets the last-night HRV in ms: the mean of the days that have one.</summary>
	public double? HrvLastNightMs { get; init; }

	/// <summary>Gets the sleep score: the mean of the days that have one.</summary>
	public double? SleepScore { get; init; }

	/// <summary>Gets the sleep duration in hours: the mean of the daily seconds divided by 3600.</summary>
	public double? SleepDurationHours { get; init; }

	/// <summary>Gets the average stress: the mean of the days that have one.</summary>
	public double? StressAvg { get; init; }

	/// <summary>Gets the low aerobic load: the mean of the days that have one.</summary>
	public double? LoadAerobicLow { get; init; }

	/// <summary>Gets the high aerobic load: the mean of the days that have one.</summary>
	public double? LoadAerobicHigh { get; init; }

	/// <summary>Gets the anaerobic load: the mean of the days that have one.</summary>
	public double? LoadAnaerobic { get; init; }

	/// <summary>Gets the acute:chronic workload ratio: the mean of the days that have one.</summary>
	public double? Acwr { get; init; }

	/// <summary>Gets the steps: the sum of the days that have one.</summary>
	public double? Steps { get; init; }

	/// <summary>Gets the weight in kg: the last reading of the week that has one.</summary>
	public double? WeightKg { get; init; }

	/// <summary>Gets the body fat in percent: the last reading of the week that has one.</summary>
	public double? BodyFatPercent { get; init; }
}
