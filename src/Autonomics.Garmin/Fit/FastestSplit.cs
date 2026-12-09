using System;
using System.Collections.Generic;

namespace Autonomics.Garmin.Fit;

/// <summary>The fastest time to cover a distance within one activity, interpolated between records.</summary>
internal static class FastestSplit
{
	/// <summary>Finds the fastest stretch of <paramref name="meters"/>; null when no start reaches it.</summary>
	/// <param name="points">The records in file order.</param>
	/// <param name="meters">The stretch length.</param>
	/// <returns>The seconds, rounded to one decimal, or null.</returns>
	public static decimal? Compute(IReadOnlyList<FitPoint> points, double meters)
	{
		var time = new List<double>();
		var distance = new List<double>();
		foreach (var point in points)
		{
			if (point.Distance is not { } d)
			{
				continue;
			}

			if (distance.Count > 0 && (d < distance[^1] || point.Seconds < time[^1]))
			{
				continue;
			}

			time.Add(point.Seconds);
			distance.Add(d);
		}

		double? best = null;
		var j = 1;
		for (var i = 0; i < distance.Count; i++)
		{
			var target = distance[i] + meters;
			j = Math.Max(j, i + 1);
			while (j < distance.Count && distance[j] < target)
			{
				j++;
			}

			if (j >= distance.Count)
			{
				break;
			}

			var share = (target - distance[j - 1]) / (distance[j] - distance[j - 1]);
			var elapsed = time[j - 1] + (share * (time[j] - time[j - 1])) - time[i];
			if (best is null || elapsed < best)
			{
				best = elapsed;
			}
		}

		return best is { } seconds ? decimal.Round((decimal)seconds, 1, MidpointRounding.AwayFromZero) : null;
	}
}
