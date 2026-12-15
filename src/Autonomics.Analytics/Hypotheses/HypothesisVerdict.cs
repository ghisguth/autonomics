namespace Autonomics.Analytics.Hypotheses;

/// <summary>The POC verdict of one hypothesis test.</summary>
public enum HypothesisVerdict
{
	/// <summary>The Benjamini-Hochberg adjusted p is under 0.05.</summary>
	Holds,

	/// <summary>The raw p is under 0.05 but fails the adjustment.</summary>
	Suggestive,

	/// <summary>The raw p is under 0.10 but fails the adjustment.</summary>
	Weak,

	/// <summary>No effect at these thresholds.</summary>
	NoEffect,

	/// <summary>The test did not fit.</summary>
	InsufficientData,
}
