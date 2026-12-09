using System.Collections.Generic;

using Autonomics.Models;

namespace Autonomics.Garmin.Fit;

/// <summary>Seconds per heart rate zone: each record's heart rate holds until the next record (sample-and-hold).</summary>
internal static class HrZoneSeconds
{
	private const uint MaxGapSeconds = 300;

	/// <summary>Computes the zone seconds; null without a profile or without heart rate.</summary>
	/// <param name="points">The records in file order.</param>
	/// <param name="profile">The zone profile in force.</param>
	/// <returns>The seconds in zones 1 to 5, or null.</returns>
	public static int[]? Compute(IReadOnlyList<FitPoint> points, HrZoneProfileDto? profile)
	{
		if (profile is null)
		{
			return null;
		}

		int[] floors = [profile.Z1Floor, profile.Z2Floor, profile.Z3Floor, profile.Z4Floor, profile.Z5Floor];
		var zones = new int[5];
		var anyHeartRate = false;
		for (var i = 0; i < points.Count; i++)
		{
			if (points[i].HeartRate is not { } heartRate)
			{
				continue;
			}

			anyHeartRate = true;
			if (i + 1 >= points.Count || points[i + 1].Seconds <= points[i].Seconds)
			{
				continue;
			}

			var gap = points[i + 1].Seconds - points[i].Seconds;
			if (gap > MaxGapSeconds)
			{
				continue;
			}

			for (var zone = floors.Length - 1; zone >= 0; zone--)
			{
				if (heartRate >= floors[zone])
				{
					zones[zone] += (int)gap;
					break;
				}
			}
		}

		return anyHeartRate ? zones : null;
	}
}
