using System.Text.Json.Serialization;

namespace Autonomics.Models;

/// <summary>The Readiness Throttle's daily directive (docs/architecture/ANALYTICS.md §8).</summary>
[JsonConverter(typeof(StrictJsonStringEnumConverter))]
public enum ThrottleCondition
{
	/// <summary>Not enough data to decide.</summary>
	[JsonStringEnumMemberName("unknown")]
	Unknown,

	/// <summary>Z4/Z5 work cleared, full strength volume (holds intervals after a short night, a falling HRV or under the interval floor).</summary>
	[JsonStringEnumMemberName("green")]
	Green,

	/// <summary>Z1/Z2 cardio only, about 30% fewer working sets at the same weights.</summary>
	[JsonStringEnumMemberName("red")]
	Red,
}
