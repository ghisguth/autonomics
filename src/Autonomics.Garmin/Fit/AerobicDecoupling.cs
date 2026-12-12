using System;
using System.Collections.Generic;
using System.Linq;

namespace Autonomics.Garmin.Fit;

/// <summary>Drift of the output-to-heart-rate ratio between the first and second half of an activity.</summary>
internal static class AerobicDecoupling
{
	private const int MinSamples = 100;

	/// <summary>Computes <c>(first half - second half) / first half</c> in percent, from power when at least <see cref="MinSamples"/> records carry both power and heart rate, else from speed.</summary>
	/// <param name="points">The records in file order.</param>
	/// <returns>The percentage rounded to two decimals, or null.</returns>
	public static decimal? Compute(IReadOnlyList<FitPoint> points)
	{
		var usePower = points.Count(p => p.HeartRate is > 0 && p.Power is not null) >= MinSamples;
		var ratios = new List<double>();
		foreach (var point in points)
		{
			var output = usePower ? point.Power : point.Speed;
			if (point.HeartRate is > 0 && output is { } value)
			{
				ratios.Add(value / point.HeartRate.Value);
			}
		}

		if (ratios.Count < MinSamples)
		{
			return null;
		}

		var middle = ratios.Count / 2;
		var first = ratios.Take(middle).Average();
		var second = ratios.Skip(middle).Average();
		if (first == 0)
		{
			return null;
		}

		return decimal.Round((decimal)((first - second) / first * 100), 2, MidpointRounding.AwayFromZero);
	}
}
