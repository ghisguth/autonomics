using System;

namespace Autonomics.Analytics.Runs;

/// <summary>The <c>activities</c> values a like-for-like comparison reads for one run. The activity name is read only to match the route rules on read; it never leaves the comparison.</summary>
public sealed class RunFacts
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

	/// <summary>Gets the name of the rule that gave the workout type.</summary>
	public string? WorkoutRule { get; init; }

	/// <summary>Gets the Garmin activity name; matched against the route rules on read and never exposed.</summary>
	public string? Name { get; init; }

	/// <summary>Gets the total elevation gain in metres; <see langword="null"/> without a FIT file.</summary>
	public decimal? ElevationGainM { get; init; }

	/// <summary>Gets where the heart rate came from: <c>strap</c>, <c>optical</c> or <c>unknown</c>.</summary>
	public required string HrSource { get; init; }

	/// <summary>Gets the distance in metres.</summary>
	public decimal? DistanceM { get; init; }

	/// <summary>Gets the elapsed time in seconds.</summary>
	public decimal? DurationS { get; init; }

	/// <summary>Gets the moving time in seconds.</summary>
	public decimal? MovingS { get; init; }

	/// <summary>Gets the average speed in metres per second.</summary>
	public decimal? AvgSpeedMps { get; init; }

	/// <summary>Gets the fastest kilometre in seconds.</summary>
	public decimal? Fastest1kS { get; init; }

	/// <summary>Gets the fastest 5 km in seconds.</summary>
	public decimal? Fastest5kS { get; init; }

	/// <summary>Gets the average heart rate.</summary>
	public int? AvgHrBpm { get; init; }

	/// <summary>Gets the maximum heart rate.</summary>
	public int? MaxHrBpm { get; init; }

	/// <summary>Gets the seconds in zone 4; <see langword="null"/> without a zone profile or FIT file.</summary>
	public int? Z4S { get; init; }

	/// <summary>Gets the average respiration rate.</summary>
	public decimal? AvgRespiration { get; init; }

	/// <summary>Gets the average power in watts.</summary>
	public int? AvgPowerW { get; init; }

	/// <summary>Gets the watts per heartbeat per minute.</summary>
	public decimal? WPerBpm { get; init; }

	/// <summary>Gets the aerobic decoupling in percent.</summary>
	public decimal? DecouplingPercent { get; init; }

	/// <summary>Gets the training load.</summary>
	public decimal? TrainingLoad { get; init; }

	/// <summary>Gets the seconds held out of the zones and the decoupling as cadence lock; null when nothing was excluded or without a FIT file.</summary>
	public int? CadenceLockExcludedS { get; init; }
}
