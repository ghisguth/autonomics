using Autonomics.Models;

namespace Autonomics.Analytics.Hypotheses;

/// <summary>One hypothesis test with its fit, its Benjamini-Hochberg verdict and its sign check.</summary>
/// <param name="Definition">The test.</param>
/// <param name="Fit">The fit of the test (H4: the best lag's).</param>
/// <param name="PAdjusted">The Benjamini-Hochberg adjusted p, null when the test did not fit.</param>
/// <param name="Verdict">The verdict; <see cref="HypothesisVerdict.InsufficientData"/> when the test did not fit.</param>
/// <param name="SignAsExpected">Whether the coefficient has the expected sign, null when the test did not fit.</param>
public sealed record HypothesisResult(HypothesisDefinition Definition, HypothesisFit Fit, double? PAdjusted, HypothesisVerdict Verdict, bool? SignAsExpected);
