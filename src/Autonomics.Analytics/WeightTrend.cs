using System;
using System.Collections.Generic;
using System.Linq;

using Autonomics.Analytics.Rollups;

namespace Autonomics.Analytics;

/// <summary>The weight trend of the body charts (docs/architecture/ANALYTICS.md §10): a time-decayed exponential moving average of every scale reading.</summary>
public static class WeightTrend
{
	/// <summary>A reading's weight in the trend halves every this many days of time, not every reading.</summary>
	public const double HalfLifeDays = 14;

	/// <summary>Computes the trend at every reading instant of the whole history.</summary>
	/// <param name="readings">Every scale reading with a weight, any order; readings that share an instant are averaged into one observation.</param>
	/// <returns>The trend in kg rounded to 2 decimals (away from zero), keyed by the reading instant; the running value stays unrounded between readings.</returns>
	public static IReadOnlyDictionary<DateTime, decimal> Calculate(IEnumerable<WeightReading> readings)
	{
		ArgumentNullException.ThrowIfNull(readings);
		var observations = readings
			.GroupBy(r => r.MeasuredLocal)
			.Select(g => (Instant: g.Key, Weight: g.Average(r => r.WeightKg)))
			.OrderBy(o => o.Instant)
			.ToList();
		var trend = new Dictionary<DateTime, decimal>(observations.Count);
		var running = 0m;
		var previous = default(DateTime);
		for (var i = 0; i < observations.Count; i++)
		{
			var (instant, weight) = observations[i];
			if (i == 0)
			{
				running = weight;
			}
			else
			{
				var alpha = 1 - Math.Pow(2, -(instant - previous).TotalDays / HalfLifeDays);
				running += (decimal)alpha * (weight - running);
			}

			previous = instant;
			trend[instant] = Rounding.Round(running, 2);
		}

		return trend;
	}
}
