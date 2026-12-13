using System.Collections.Generic;

using Autonomics.Models;

namespace Autonomics.Garmin.Fit;

/// <summary>Seconds per heart rate zone: each record's heart rate holds until the next record or the next timer stop (sample-and-hold).</summary>
internal static class HrZoneSeconds
{
	private const uint MaxHoldSeconds = 300;

	/// <summary>Computes the zone seconds; null without a profile or without heart rate.</summary>
	/// <param name="points">The records in file order.</param>
	/// <param name="timerEvents">The timer start and stop events, in time order.</param>
	/// <param name="profile">The zone profile in force.</param>
	/// <returns>The seconds in zones 1 to 5, or null.</returns>
	public static int[]? Compute(IReadOnlyList<FitPoint> points, IReadOnlyList<FitTimerEvent> timerEvents, HrZoneProfileDto? profile)
	{
		if (profile is null)
		{
			return null;
		}

		int[] floors = [profile.Z1Floor, profile.Z2Floor, profile.Z3Floor, profile.Z4Floor, profile.Z5Floor];
		var zones = new int[5];
		var anyHeartRate = false;
		var running = true;
		var next = 0;
		for (var i = 0; i < points.Count; i++)
		{
			while (next < timerEvents.Count && timerEvents[next].Seconds <= points[i].Seconds)
			{
				running = timerEvents[next].Running;
				next++;
			}

			if (points[i].HeartRate is not { } heartRate)
			{
				continue;
			}

			anyHeartRate = true;
			if (!running || i + 1 >= points.Count || points[i + 1].Seconds <= points[i].Seconds)
			{
				continue;
			}

			var end = HoldEnd(points[i + 1].Seconds, timerEvents, next);
			var held = end - points[i].Seconds;
			if (held > MaxHoldSeconds)
			{
				continue;
			}

			for (var zone = floors.Length - 1; zone >= 0; zone--)
			{
				if (heartRate >= floors[zone])
				{
					zones[zone] += (int)held;
					break;
				}
			}
		}

		return anyHeartRate ? zones : null;
	}

	private static uint HoldEnd(uint nextRecord, IReadOnlyList<FitTimerEvent> timerEvents, int from)
	{
		for (var j = from; j < timerEvents.Count; j++)
		{
			if (timerEvents[j].Seconds < nextRecord && !timerEvents[j].Running)
			{
				return timerEvents[j].Seconds;
			}
		}

		return nextRecord;
	}
}
