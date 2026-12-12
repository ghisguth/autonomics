using System;
using System.Collections.Generic;

using Autonomics.Analytics.Strength;

namespace Autonomics.Analytics.Activities;

/// <summary>The <c>activities</c> values and, for a strength session, the <c>strength_sets</c> entries the activity list reads. The activity name is never part of it.</summary>
public sealed class ActivityFacts
{
	/// <summary>Gets the Garmin activity id.</summary>
	public required long ActivityId { get; init; }

	/// <summary>Gets the local start time.</summary>
	public required DateTime StartTimeLocal { get; init; }

	/// <summary>Gets the local day.</summary>
	public required DateOnly Date { get; init; }

	/// <summary>Gets the Garmin type key.</summary>
	public string? TypeKey { get; init; }

	/// <summary>Gets the stored workout type (wire name); set exactly for runs.</summary>
	public string? WorkoutType { get; init; }

	/// <summary>Gets the distance in metres.</summary>
	public decimal? DistanceM { get; init; }

	/// <summary>Gets the timer duration in seconds.</summary>
	public decimal? DurationS { get; init; }

	/// <summary>Gets the moving time in seconds.</summary>
	public decimal? MovingS { get; init; }

	/// <summary>Gets the elevation gain in metres.</summary>
	public decimal? ElevationGainM { get; init; }

	/// <summary>Gets the average speed in metres per second.</summary>
	public decimal? AvgSpeedMps { get; init; }

	/// <summary>Gets the training load.</summary>
	public decimal? TrainingLoad { get; init; }

	/// <summary>Gets the aerobic training effect.</summary>
	public decimal? AerobicTe { get; init; }

	/// <summary>Gets the anaerobic training effect.</summary>
	public decimal? AnaerobicTe { get; init; }

	/// <summary>Gets the average respiration rate.</summary>
	public decimal? AvgRespiration { get; init; }

	/// <summary>Gets the average heart rate.</summary>
	public int? AvgHrBpm { get; init; }

	/// <summary>Gets the maximum heart rate.</summary>
	public int? MaxHrBpm { get; init; }

	/// <summary>Gets the average power in watts.</summary>
	public int? AvgPowerW { get; init; }

	/// <summary>Gets the watts per heart-rate beat.</summary>
	public decimal? WPerBpm { get; init; }

	/// <summary>Gets the aerobic decoupling in percent.</summary>
	public decimal? DecouplingPercent { get; init; }

	/// <summary>Gets the fastest kilometre in seconds.</summary>
	public decimal? Fastest1kS { get; init; }

	/// <summary>Gets the fastest five kilometres in seconds.</summary>
	public decimal? Fastest5kS { get; init; }

	/// <summary>Gets where the heart rate came from.</summary>
	public required string HrSource { get; init; }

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

	/// <summary>Gets every stored exercise entry of a strength session, in entry order; empty for any other activity.</summary>
	public IReadOnlyList<StrengthSetFacts> Sets { get; init; } = [];
}
