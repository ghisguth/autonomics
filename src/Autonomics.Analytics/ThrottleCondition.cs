namespace Autonomics.Analytics;

/// <summary>The Readiness Throttle's daily directive (docs/architecture/ANALYTICS.md §8).</summary>
public enum ThrottleCondition
{
	/// <summary>Not enough data to decide.</summary>
	Unknown,

	/// <summary>Z4/Z5 work cleared, full strength volume.</summary>
	Green,

	/// <summary>Z1/Z2 cardio only, about 30% fewer working sets at the same weights.</summary>
	Red,
}
