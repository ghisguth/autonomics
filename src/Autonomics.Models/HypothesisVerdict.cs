using System.Text.Json.Serialization;

namespace Autonomics.Models;

/// <summary>The POC verdict of one hypothesis test.</summary>
[JsonConverter(typeof(StrictJsonStringEnumConverter))]
public enum HypothesisVerdict
{
	/// <summary>The Benjamini-Hochberg adjusted p is under 0.05.</summary>
	[JsonStringEnumMemberName("holds")]
	Holds,

	/// <summary>The raw p is under 0.05 but fails the adjustment.</summary>
	[JsonStringEnumMemberName("suggestive")]
	Suggestive,

	/// <summary>The raw p is under 0.10 but fails the adjustment.</summary>
	[JsonStringEnumMemberName("weak")]
	Weak,

	/// <summary>No effect at these thresholds.</summary>
	[JsonStringEnumMemberName("noEffect")]
	NoEffect,

	/// <summary>The test did not fit.</summary>
	[JsonStringEnumMemberName("insufficientData")]
	InsufficientData,
}
