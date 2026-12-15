namespace Autonomics.Analytics.Hypotheses;

/// <summary>Why a hypothesis test did not fit; <see cref="None"/> is a fitted test.</summary>
public enum HypothesisFitFailure
{
	/// <summary>The test fitted.</summary>
	None,

	/// <summary>Fewer than the minimum kept pairs.</summary>
	InsufficientData,

	/// <summary>The predictor was constant over the kept pairs.</summary>
	ConstantPredictor,
}
