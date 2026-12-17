using System;
using System.Collections.Generic;

using Autonomics.Models;

namespace Autonomics.Garmin.Fit;

/// <summary>Seconds per heart rate zone: each record's heart rate holds until the next record or the next timer stop (sample-and-hold).</summary>
internal static class HrZoneSeconds
{
	private const uint MaxHoldSeconds = 300;

	/// <summary>Computes the zone seconds and the cadence-lock seconds; null zones without a profile or without heart rate.</summary>
	/// <param name="points">The records in file order.</param>
	/// <param name="timerEvents">The timer start and stop events, in time order.</param>
	/// <param name="profile">The zone profile in force.</param>
	/// <param name="isCadenceLock">Whether a record is cadence lock, treated like a missing heart rate but counted in <see cref="ZoneResult.CadenceLockExcludedS"/>; null never locks.</param>
	/// <returns>The seconds in zones 1 to 5 and the seconds held out of them as cadence lock.</returns>
	public static ZoneResult Compute(IReadOnlyList<FitPoint> points, IReadOnlyList<FitTimerEvent> timerEvents, HrZoneProfileDto? profile, Func<FitPoint, bool>? isCadenceLock)
	{
		int[]? floors = profile is null ? null : [profile.Z1Floor, profile.Z2Floor, profile.Z3Floor, profile.Z4Floor, profile.Z5Floor];
		var zones = new int[5];
		var anyHeartRate = false;
		var running = true;
		var next = 0;
		var excluded = 0;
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

			if (isCadenceLock?.Invoke(points[i]) == true)
			{
				excluded += (int)held;
				continue;
			}

			if (floors is null)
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

		return new ZoneResult(floors is not null && anyHeartRate ? zones : null, excluded);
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

	/// <summary>The zone seconds (null without a profile or heart rate) and the cadence-lock seconds held out of them.</summary>
	internal sealed record ZoneResult(int[]? Zones, int CadenceLockExcludedS);
}
