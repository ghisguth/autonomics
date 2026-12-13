using System;
using System.Linq;

using Autonomics.Models;

namespace Autonomics.Garmin.Fit;

/// <summary>Extracts the FIT-derived scalars of an activity from its original zip, in memory.</summary>
public static class FitScalarExtractor
{
	private const double OneKilometer = 1000;
	private const double FiveKilometers = 5000;

	/// <summary>Decodes the zip and computes the scalars.</summary>
	/// <param name="zipBytes">The original activity zip.</param>
	/// <param name="zoneProfile">The zone profile in force on the activity date, if any.</param>
	/// <returns>The scalars, or null when the zip holds no FIT file.</returns>
	/// <exception cref="FitDecodeException">The zip holds several FIT files or the file cannot be decoded.</exception>
	public static FitActivityScalars? Extract(byte[] zipBytes, HrZoneProfileDto? zoneProfile)
	{
		ArgumentNullException.ThrowIfNull(zipBytes);
		if (FitReader.Read(zipBytes) is not { } content)
		{
			return null;
		}

		var zones = HrZoneSeconds.Compute(content.Points, content.TimerEvents, zoneProfile);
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
			ZoneProfileId = zones is null ? null : zoneProfile?.Id,
			Z1S = zones?[0],
			Z2S = zones?[1],
			Z3S = zones?[2],
			Z4S = zones?[3],
			Z5S = zones?[4],
			DecouplingPercent = AerobicDecoupling.Compute(content.Points),
			Fastest1kS = FastestSplit.Compute(content.Points, OneKilometer),
			Fastest5kS = FastestSplit.Compute(content.Points, FiveKilometers),
			AvgHrBpm = avgHr,
			AvgPowerW = avgPower,
			WPerBpm = wPerBpm,
		};
	}
}
