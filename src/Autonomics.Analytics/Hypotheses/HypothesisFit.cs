using System;

using Autonomics.Models;

namespace Autonomics.Analytics.Hypotheses;

/// <summary>The fit of one hypothesis at one lag; every value but the counts and the failure is
/// <see langword="null"/> when the test did not fit.</summary>
/// <param name="LagWeeks">The lag the fit was computed at.</param>
/// <param name="N">The kept pairs.</param>
/// <param name="EffectiveN">The Quenouille effective sample size, at least 3 and never more than
/// <paramref name="N"/> (M4.60 caps it; display only, the p values do not use it).</param>
/// <param name="WindowStart">The first kept week, null without a fit.</param>
/// <param name="WindowEnd">The last kept week, null without a fit.</param>
/// <param name="PearsonR">The Pearson correlation of the kept pairs, null without a fit.</param>
/// <param name="Coefficient">The slope, null without a fit.</param>
/// <param name="StandardError">The HAC standard error of the slope, null without a fit.</param>
/// <param name="TStatistic">The slope t statistic, null without a fit.</param>
/// <param name="PRaw">The raw two-sided Student's t p of the slope (df = n − 2), null without a fit.</param>
/// <param name="RSquared">The R squared of the fit, null without a fit.</param>
/// <param name="Failure">Why the test did not fit.</param>
public sealed record HypothesisFit(int LagWeeks, int N, int EffectiveN, DateOnly? WindowStart, DateOnly? WindowEnd, double? PearsonR, double? Coefficient, double? StandardError, double? TStatistic, double? PRaw, double? RSquared, HypothesisFitFailure Failure);
