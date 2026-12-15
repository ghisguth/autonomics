namespace Autonomics.Analytics.Hypotheses;

/// <summary>An OLS fit with Newey-West HAC standard errors (docs/architecture/ANALYTICS.md §12).</summary>
/// <param name="Intercept">The fitted intercept.</param>
/// <param name="Slope">The fitted slope.</param>
/// <param name="InterceptStandardError">The HAC standard error of the intercept.</param>
/// <param name="SlopeStandardError">The HAC standard error of the slope.</param>
/// <param name="InterceptT">The intercept t statistic, 0 when its standard error is at most 1e-12.</param>
/// <param name="SlopeT">The slope t statistic, 0 when its standard error is at most 1e-12.</param>
/// <param name="InterceptP">The two-sided normal p of the intercept.</param>
/// <param name="SlopeP">The two-sided normal p of the slope.</param>
/// <param name="RSquared">The R squared, 0 when the total sum of squares is at most 1e-12.</param>
public sealed record RegressionFit(double Intercept, double Slope, double InterceptStandardError, double SlopeStandardError, double InterceptT, double SlopeT, double InterceptP, double SlopeP, double RSquared);
