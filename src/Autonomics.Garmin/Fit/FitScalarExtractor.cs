using System;
using System.Linq;

using Autonomics.Models;

namespace Autonomics.Garmin.Fit;

/// <summary>Extracts the FIT-derived scalars of an activity from its original zip, in memory.</summary>
public static class FitScalarExtractor
{
	private const double OneKilometer = 1000;
	private const double FiveKilometers = 5000;

	// A sample below this speed is a stopped or drifting runner (a light, GPS jitter), never cadence lock, whatever its heart rate.
	private const double MinMovingSpeedMps = 1.0;

	/// <summary>Decodes the zip and computes the scalars.</summary>
	/// <param name="zipBytes">The original activity zip.</param>
	/// <param name="zoneProfile">The zone profile in force on the activity date, if any.</param>
	/// <param name="cadenceLockHrBpm">The heart rate above which an outdoor running sample counts as cadence lock.</param>
	/// <param name="cadenceLockPaceSPerKm">The pace in seconds per kilometre slower than which an outdoor running sample counts as cadence lock.</param>
	/// <returns>The scalars, or null when the zip holds no FIT file.</returns>
	/// <exception cref="FitDecodeException">The zip holds several FIT files or the file cannot be decoded.</exception>
	public static FitActivityScalars? Extract(byte[] zipBytes, HrZoneProfileDto? zoneProfile, int cadenceLockHrBpm, int cadenceLockPaceSPerKm)
	{
		ArgumentNullException.ThrowIfNull(zipBytes);
		if (FitReader.Read(zipBytes) is not { } content)
		{
			return null;
		}

		var isTreadmill = content.Sessions.Any(s => s.IsTreadmill);

		// Cadence lock: a high heart rate at a slow pace on an outdoor run, where the watch multiplies a stumble into a fake effort.
		Func<FitPoint, bool>? isCadenceLock = isTreadmill
			? null
			: point => point.HeartRate is { } heartRate && heartRate > cadenceLockHrBpm
				&& point.Speed is >= MinMovingSpeedMps and { } speed
				&& OneKilometer / speed > cadenceLockPaceSPerKm;

		var zones = HrZoneSeconds.Compute(content.Points, content.TimerEvents, zoneProfile, isCadenceLock);
		var zoneSeconds = zones.Zones;
		var points = isCadenceLock is null ? content.Points : [.. content.Points.Select(p => isCadenceLock(p) ? p with { HeartRate = null } : p)];
		var hasHeartRate = content.Points.Any(p => p.HeartRate is not null);
		int? avgHr = null;
		int? avgPower = null;
		decimal? wPerBpm = null;
		if (content.Sessions.Count == 1)
		{
			avgHr = content.Sessions[0].AvgHeartRate;
			avgPower = content.Sessions[0].AvgPower;
			if (avgHr is > 0 && avgPower is > 0)
			{
				wPerBpm = decimal.Round((decimal)avgPower.Value / avgHr.Value, 2, MidpointRounding.AwayFromZero);
			}
		}

		return new FitActivityScalars
		{
			HrSource = content.HasStrap ? HrSource.Strap : hasHeartRate ? HrSource.Optical : HrSource.Unknown,
			IsTreadmill = isTreadmill,
			CadenceLockExcludedS = isTreadmill ? null : zones?.CadenceLockExcludedS,
			ZoneProfileId = zoneSeconds is null ? null : zoneProfile?.Id,
			Z1S = zoneSeconds?[0],
			Z2S = zoneSeconds?[1],
			Z3S = zoneSeconds?[2],
			Z4S = zoneSeconds?[3],
			Z5S = zoneSeconds?[4],
			DecouplingPercent = AerobicDecoupling.Compute(points),
			Fastest1kS = FastestSplit.Compute(content.Points, OneKilometer),
			Fastest5kS = FastestSplit.Compute(content.Points, FiveKilometers),
			AvgHrBpm = avgHr,
			AvgPowerW = avgPower,
			WPerBpm = wPerBpm,
		};
	}
}
