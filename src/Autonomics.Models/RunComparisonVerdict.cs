using System.Text.Json.Serialization;

namespace Autonomics.Models;

/// <summary>The first-to-latest verdict of a like-for-like comparison (docs/architecture/ANALYTICS.md §5).</summary>
[JsonConverter(typeof(StrictJsonStringEnumConverter))]
public enum RunComparisonVerdict
{
	/// <summary>Fewer than two sessions, or the judging metric is missing.</summary>
	[JsonStringEnumMemberName("insufficientData")]
	InsufficientData,

	/// <summary>The effort-matched metric got better.</summary>
	[JsonStringEnumMemberName("improving")]
	Improving,

	/// <summary>The effort-matched metric got worse.</summary>
	[JsonStringEnumMemberName("regressing")]
	Regressing,

	/// <summary>Slower pace at a clearly lower heart rate or respiration (steady state only).</summary>
	[JsonStringEnumMemberName("easierAtSlowerPace")]
	EasierAtSlowerPace,

	/// <summary>No clear direction.</summary>
	[JsonStringEnumMemberName("mixed")]
	Mixed,
}
