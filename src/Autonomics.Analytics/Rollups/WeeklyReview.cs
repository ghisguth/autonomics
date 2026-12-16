using System;
using System.Collections.Generic;
using System.Linq;

using Autonomics.Models;

namespace Autonomics.Analytics.Rollups;

/// <summary>The weekly review (docs/architecture/ANALYTICS.md §7): the latest full non-empty week W against the prior full week and the baseline mean, six metrics rounded away from zero; null when the range holds fewer than two full non-empty weeks.</summary>
public static class WeeklyReview
{
	/// <summary>Computes the review of a range's weeks with the same window rule as the digest.</summary>
	/// <param name="weeks">The weekly rollups of the range, oldest first.</param>
	/// <param name="nightlySleep">Each week's nightly sleep — its sleep sum over the nights that have sleep, unrounded — by week; null when no night has sleep.</param>
	/// <returns>The review, or null when fewer than two full non-empty weeks exist.</returns>
	public static WeeklyReviewDto? Calculate(IReadOnlyList<WeeklyRollupDto> weeks, IReadOnlyDictionary<DateOnly, decimal?> nightlySleep)
	{
		ArgumentNullException.ThrowIfNull(weeks);
		ArgumentNullException.ThrowIfNull(nightlySleep);
		var (full, baseline) = WeeklyRollups.Window(weeks);
		if (full.Count < 2)
		{
			return null;
		}

		var latest = full[^1];
		var prior = full[^2];
		return new WeeklyReviewDto
		{
			WeekStart = latest.WeekStart,
			BaselineWeeks = baseline.Count,
			Metrics =
			[
				Metric(WeeklyReviewMetric.TotalLoad, latest.Training.TotalLoad, Difference(latest.Training.TotalLoad, prior.Training.TotalLoad), baseline.Select(w => (decimal?)w.Training.TotalLoad)),
				Metric(WeeklyReviewMetric.RunDistanceKm, latest.Training.RunDistanceKm, Difference(latest.Training.RunDistanceKm, prior.Training.RunDistanceKm), baseline.Select(w => (decimal?)w.Training.RunDistanceKm)),
				Metric(WeeklyReviewMetric.StrengthSessions, latest.Training.StrengthSessions, Difference(latest.Training.StrengthSessions, prior.Training.StrengthSessions), baseline.Select(w => (decimal?)w.Training.StrengthSessions)),
				Metric(WeeklyReviewMetric.HrvLastNightMs, latest.Wellness.HrvLastNightMs, Difference(latest.Wellness.HrvLastNightMs, prior.Wellness.HrvLastNightMs), baseline.Select(w => w.Wellness.HrvLastNightMs)),
				Metric(WeeklyReviewMetric.SleepS, nightlySleep[latest.WeekStart], Difference(nightlySleep[latest.WeekStart], nightlySleep[prior.WeekStart]), baseline.Select(w => nightlySleep[w.WeekStart])),
				Metric(WeeklyReviewMetric.WeightKg, latest.Body.WeightKg, Difference(latest.Body.WeightKg, prior.Body.WeightKg), baseline.Select(w => w.Body.WeightKg)),
			],
		};
	}

	private static WeeklyReviewMetricDto Metric(WeeklyReviewMetric metric, decimal? value, decimal? change, IEnumerable<decimal?> baselineValues)
	{
		var decimals = metric == WeeklyReviewMetric.SleepS ? 0 : 1;
		var present = baselineValues.OfType<decimal>().ToList();
		return new WeeklyReviewMetricDto
		{
			Metric = metric,
			Value = value is null ? null : Rounding.Round(value.Value, decimals),
			Change = change is null ? null : Rounding.Round(change.Value, decimals),
			Mean = present.Count == 0 ? null : Rounding.Round(present.Sum() / present.Count, decimals),
		};
	}

	private static decimal? Difference(decimal? value, decimal? other) => value is null || other is null ? null : value.Value - other.Value;
}
