namespace Autonomics.Analytics.Hypotheses;

/// <summary>One row of the H4 lag scan.</summary>
/// <param name="Fit">The fit of one lag.</param>
/// <param name="IsBest">Whether this lag has the smallest raw p among the fitted lags (the first on a tie).</param>
public sealed record HypothesisLagScanRow(HypothesisFit Fit, bool IsBest);
