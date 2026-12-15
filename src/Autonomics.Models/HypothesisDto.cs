using System;

namespace Autonomics.Models;

/// <summary>One hypothesis test with its fit on the wire: every field of the engine's fit, the Benjamini-Hochberg verdict and the sign check.</summary>
public sealed class HypothesisDto
{
	/// <summary>Gets the POC key (H1 … H10b).</summary>
	public required string Key { get; init; }

	/// <summary>Gets the series the test predicts from.</summary>
	public required HypothesisSeries Predictor { get; init; }

	/// <summary>Gets the series the test predicts.</summary>
	public required HypothesisSeries Outcome { get; init; }

	/// <summary>Gets the lag the fit was computed at; never null (the definition's lag is null for the scanning H4).</summary>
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

	/// <summary>Gets the Benjamini-Hochberg adjusted p, unrounded, <see langword="null"/> when the test did not fit.</summary>
	public double? PAdjusted { get; init; }

	/// <summary>Gets the verdict; <see cref="HypothesisVerdict.InsufficientData"/> when the test did not fit.</summary>
	public required HypothesisVerdict Verdict { get; init; }

	/// <summary>Gets whether the coefficient has the expected sign, <see langword="null"/> when the test did not fit.</summary>
	public bool? SignAsExpected { get; init; }
}
