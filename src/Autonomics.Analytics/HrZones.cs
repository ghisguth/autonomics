using System;
using System.Collections.Generic;

using Autonomics.Models;

namespace Autonomics.Analytics;

/// <summary>HR zone floors and the profile in force on a date (docs/architecture/ANALYTICS.md §3).</summary>
public static class HrZones
{
	/// <summary>The number of zones.</summary>
	public const int ZoneCount = 5;

	/// <summary>Computes the five zone floors of a method; midpoints round away from zero.</summary>
	/// <param name="method"><see cref="HrZoneMethod.PercentMax"/> or <see cref="HrZoneMethod.Hrr"/>.</param>
	/// <param name="maxHrBpm">The maximum heart rate.</param>
	/// <param name="restingHrBpm">The resting heart rate (used by <see cref="HrZoneMethod.Hrr"/>).</param>
	/// <returns>The floors of zones 1 to 5, in beats per minute.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The method is <see cref="HrZoneMethod.Garmin"/>, whose floors are given, not derived.</exception>
	public static IReadOnlyList<int> Floors(HrZoneMethod method, int maxHrBpm, int restingHrBpm)
	{
		var (offset, span) = method switch
		{
			HrZoneMethod.PercentMax => (0, maxHrBpm),
			HrZoneMethod.Hrr => (restingHrBpm, maxHrBpm - restingHrBpm),
			HrZoneMethod.Garmin => throw new ArgumentOutOfRangeException(nameof(method), method, "Garmin floors are given, not derived."),
			_ => throw new ArgumentOutOfRangeException(nameof(method), method, "Unknown method."),
		};

		// Integer arithmetic: the fractions are 5/10 to 9/10, so a binary double never decides a .5 midpoint.
		var floors = new int[ZoneCount];
		for (var zone = 0; zone < ZoneCount; zone++)
		{
			floors[zone] = offset + (int)Math.Round(span * (zone + 5) / 10m, MidpointRounding.AwayFromZero);
		}

		return floors;
	}

	/// <summary>Returns the profile in force on a date: the one with the greatest <c>ValidFrom</c> on or before it.</summary>
	/// <param name="profiles">The profiles, in any order.</param>
	/// <param name="date">The local calendar day.</param>
	/// <returns>The profile, or <see langword="null"/> before the first profile starts.</returns>
	public static HrZoneProfileDto? InForce(IEnumerable<HrZoneProfileDto> profiles, DateOnly date)
	{
		ArgumentNullException.ThrowIfNull(profiles);
		HrZoneProfileDto? best = null;
		foreach (var profile in profiles)
		{
			if (profile.ValidFrom <= date && (best is null || profile.ValidFrom > best.ValidFrom))
			{
				best = profile;
			}
		}

		return best;
	}
}
