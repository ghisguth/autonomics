using System;
using System.Collections.Generic;

namespace Autonomics.Analytics.Projections;

/// <summary>One projected row of <c>activities</c> with the strength sets that belong to it.</summary>
public sealed record ActivityRow
{
	/// <summary>Gets the Garmin activity id.</summary>
	public required long ActivityId { get; init; }

	/// <summary>Gets the local start time.</summary>
	public required DateTime StartTimeLocal { get; init; }

	/// <summary>Gets the date part of <see cref="StartTimeLocal"/>.</summary>
	public required DateOnly Date { get; init; }

	/// <summary>Gets the Garmin activity type key.</summary>
	public string? TypeKey { get; init; }

	/// <summary>Gets the activity name.</summary>
	public string? Name { get; init; }

	/// <summary>Gets the distance in meters, as delivered.</summary>
	public decimal? DistanceM { get; init; }

	/// <summary>Gets the timer duration in seconds.</summary>
	public decimal? DurationS { get; init; }

	/// <summary>Gets the moving time in seconds.</summary>
	public decimal? MovingS { get; init; }

	/// <summary>Gets the elevation gain in meters.</summary>
	public decimal? ElevationGainM { get; init; }

	/// <summary>Gets the average speed in meters per second.</summary>
	public decimal? AvgSpeedMps { get; init; }

	/// <summary>Gets the Garmin training load.</summary>
	public decimal? TrainingLoad { get; init; }

	/// <summary>Gets the aerobic training effect.</summary>
	public decimal? AerobicTe { get; init; }

	/// <summary>Gets the anaerobic training effect.</summary>
	public decimal? AnaerobicTe { get; init; }

	/// <summary>Gets the average respiration rate in breaths per minute.</summary>
	public decimal? AvgRespiration { get; init; }

	/// <summary>Gets the average heart rate in beats per minute.</summary>
	public int? AvgHrBpm { get; init; }

	/// <summary>Gets the maximum heart rate in beats per minute.</summary>
	public int? MaxHrBpm { get; init; }

	/// <summary>Gets the average power in watts.</summary>
	public int? AvgPowerW { get; init; }

	/// <summary>Gets the average power divided by the average heart rate, two decimals.</summary>
	public decimal? WPerBpm { get; init; }

	/// <summary>Gets the aerobic decoupling in percent (FIT only).</summary>
	public decimal? DecouplingPercent { get; init; }

	/// <summary>Gets the fastest 1 km in seconds.</summary>
	public decimal? Fastest1kS { get; init; }

	/// <summary>Gets the fastest 5 km in seconds.</summary>
	public decimal? Fastest5kS { get; init; }

	/// <summary>Gets where the heart rate came from: <c>strap</c>, <c>optical</c> or <c>unknown</c>.</summary>
	public required string HrSource { get; init; }

	/// <summary>Gets the zone profile the zone seconds were computed against.</summary>
	public long? ZoneProfileId { get; init; }

	/// <summary>Gets the seconds in zone 1.</summary>
	public int? Z1S { get; init; }

	/// <summary>Gets the seconds in zone 2.</summary>
	public int? Z2S { get; init; }

	/// <summary>Gets the seconds in zone 3.</summary>
	public int? Z3S { get; init; }

	/// <summary>Gets the seconds in zone 4.</summary>
	public int? Z4S { get; init; }

	/// <summary>Gets the seconds in zone 5.</summary>
	public int? Z5S { get; init; }

	/// <summary>Gets the seconds held out of the zones and the decoupling as cadence lock; null without a FIT file or for a treadmill run.</summary>
	public int? CadenceLockExcludedS { get; init; }

	/// <summary>Gets the workout type (wire name, e.g. <c>longZ2</c>), or <see langword="null"/> when the activity is not a run.</summary>
	public string? WorkoutType { get; init; }

	/// <summary>Gets the name of the rule that gave <see cref="WorkoutType"/>, or <see langword="null"/> when none matched.</summary>
	public string? WorkoutRule { get; init; }

	/// <summary>Gets the sha256 of the zip the FIT values came from.</summary>
	public string? FitSha256 { get; init; }

	/// <summary>Gets the version of the FIT extraction rules.</summary>
	public int? FitVersion { get; init; }

	/// <summary>Gets the version of the projector that produced the row.</summary>
	public required int ProjectorVersion { get; init; }

	/// <summary>Gets the strength sets of the activity, in array order.</summary>
	public required IReadOnlyList<StrengthSetRow> Sets { get; init; }
}
