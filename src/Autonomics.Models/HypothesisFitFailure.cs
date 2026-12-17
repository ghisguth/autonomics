using System.Text.Json.Serialization;

namespace Autonomics.Models;

/// <summary>Why a hypothesis test did not fit; <see cref="None"/> is a fitted test.</summary>
[JsonConverter(typeof(StrictJsonStringEnumConverter))]
public enum HypothesisFitFailure
{
	/// <summary>The test fitted.</summary>
	[JsonStringEnumMemberName("none")]
	None,

	/// <summary>Fewer than the minimum kept pairs.</summary>
	[JsonStringEnumMemberName("insufficientData")]
	InsufficientData,

	/// <summary>The predictor was constant over the kept pairs.</summary>
	[JsonStringEnumMemberName("constantPredictor")]
	ConstantPredictor,
}
