namespace Autonomics.Models;

/// <summary>One row of the weekly review: the digest week's value, its change against the prior full week and the baseline mean, each null when no week has the value.</summary>
public sealed class WeeklyReviewMetricDto
{
	/// <summary>Gets the metric the row is about.</summary>
	public required WeeklyReviewMetric Metric { get; init; }

	/// <summary>Gets the digest week's value, rounded away from zero (1 decimal, sleep seconds whole).</summary>
	public decimal? Value { get; init; }

	/// <summary>Gets the value minus the prior full week's, null when either week lacks it.</summary>
	public decimal? Change { get; init; }

	/// <summary>Gets the mean of the baseline weeks' present values, null when none has it.</summary>
	public decimal? Mean { get; init; }
}
