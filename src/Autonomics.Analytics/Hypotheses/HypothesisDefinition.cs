using Autonomics.Models;

namespace Autonomics.Analytics.Hypotheses;

/// <summary>One POC hypothesis test: its key, the series it predicts from and onto, and its expected direction.</summary>
/// <param name="Key">The POC key (H1 … H10b).</param>
/// <param name="Predictor">The series the test predicts from.</param>
/// <param name="Outcome">The series the test predicts.</param>
/// <param name="LagWeeks">The weeks the predictor is shifted; <see langword="null"/> scans 1 to <c>MaxScanLag</c> (H4 only).</param>
/// <param name="ExpectedSign">The expected sign of the coefficient: +1 or −1 (POC <c>HYPOTHESIS_META</c>).</param>
public sealed record HypothesisDefinition(string Key, HypothesisSeries Predictor, HypothesisSeries Outcome, int? LagWeeks, int ExpectedSign);
