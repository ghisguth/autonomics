using System.Text.Json.Serialization;

namespace Autonomics.Models;

/// <summary>What a like-for-like comparison of one workout type is judged on (docs/architecture/ANALYTICS.md §5).</summary>
[JsonConverter(typeof(StrictJsonStringEnumConverter))]
public enum RunComparisonBasis
{
	/// <summary>The peak portion: fastest 1 km and max heart rate, for the hard workout types.</summary>
	[JsonStringEnumMemberName("peak")]
	Peak,

	/// <summary>The steady state: average pace, heart rate and respiration, for the easy and long workout types.</summary>
	[JsonStringEnumMemberName("steadyState")]
	SteadyState,

	/// <summary>Heart rate only: the treadmill group, where pace comes from the foot pod and never judges.</summary>
	[JsonStringEnumMemberName("heartRate")]
	HeartRate,
}
