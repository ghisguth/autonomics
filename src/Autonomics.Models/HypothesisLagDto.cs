using System;

namespace Autonomics.Models;

/// <summary>One row of the H4 lag scan on the wire: the fit of one lag and whether it is the best.</summary>
public sealed class HypothesisLagDto
{
	/// <summary>Gets the lag the fit was computed at.</summary>
	public required int LagWeeks { get; init; }

	/// <summary>Gets the kept pairs.</summary>
	public required int N { get; init; }

	/// <summary>Gets the Quenouille effective sample size; it can exceed <see cref="N"/> when the two lag-1 autocorrelations have opposite signs (the POC's behaviour).</summary>
	public required int EffectiveN { get; init; }

	/// <summary>Gets the first kept week, <see langword="null"/> without a fit.</summary>
	public DateOnly? WindowStart { get; init; }

	/// <summary>Gets the last kept week, <see langword="null"/> without a fit.</summary>
	public DateOnly? WindowEnd { get; init; }

	/// <summary>Gets the Pearson correlation of the kept pairs (3 decimals), <see langword="null"/> without a fit.</summary>
	public double? PearsonR { get; init; }

	/// <summary>Gets the slope (5 decimals), <see langword="null"/> without a fit.</summary>
	public double? Coefficient { get; init; }

	/// <summary>Gets the HAC standard error of the slope (5 decimals), <see langword="null"/> without a fit.</summary>
	public double? StandardError { get; init; }

	/// <summary>Gets the slope t statistic (3 decimals), <see langword="null"/> without a fit.</summary>
	public double? TStatistic { get; init; }

	/// <summary>Gets the raw two-sided p of the slope, unrounded (a <c>decimal</c> cannot hold it), <see langword="null"/> without a fit.</summary>
	public double? PRaw { get; init; }

	/// <summary>Gets the R squared of the fit (4 decimals), <see langword="null"/> without a fit.</summary>
	public double? RSquared { get; init; }

	/// <summary>Gets why the test did not fit; <see cref="HypothesisFitFailure.None"/> is a fitted test.</summary>
	public required HypothesisFitFailure Failure { get; init; }

	/// <summary>Gets whether this lag has the smallest raw p among the fitted lags (the first on a tie).</summary>
	public required bool IsBest { get; init; }
}
