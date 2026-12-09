namespace Autonomics.Analytics;

/// <summary>The three signals the Readiness Throttle judges, for one day. A missing signal is <see langword="null"/>.</summary>
public sealed class ThrottleInputs
{
	/// <summary>Gets the 7-day average HRV in milliseconds.</summary>
	public double? HrvSevenDayAverageMs { get; init; }

	/// <summary>Gets the 3-day average sleep score.</summary>
	public double? SleepScoreThreeDayAverage { get; init; }

	/// <summary>Gets the 3-day average training readiness.</summary>
	public double? ReadinessThreeDayAverage { get; init; }
}
