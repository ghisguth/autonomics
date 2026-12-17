namespace Autonomics.Garmin.Fit;

/// <summary>The scalars extracted from one activity FIT file (F-103). Null means the file does not support the value.</summary>
public sealed record FitActivityScalars
{
	/// <summary>The extraction rule version; raised on any rule change so projections can be recomputed.</summary>
	public const int Version = 4;

	/// <summary>Gets where the heart rate came from.</summary>
	public required HrSource HrSource { get; init; }

	/// <summary>Gets whether the session is a treadmill run; foot-pod pace never counts as cadence lock there.</summary>
	public bool IsTreadmill { get; init; }

	/// <summary>Gets the seconds held out of the zone seconds and the decoupling as cadence lock; null for a treadmill run.</summary>
	public int? CadenceLockExcludedS { get; init; }

	/// <summary>Gets the id of the zone profile the zone seconds were computed against.</summary>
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

	/// <summary>Gets the aerobic decoupling in percent.</summary>
	public decimal? DecouplingPercent { get; init; }

	/// <summary>Gets the fastest 1 km in seconds.</summary>
	public decimal? Fastest1kS { get; init; }

	/// <summary>Gets the fastest 5 km in seconds.</summary>
	public decimal? Fastest5kS { get; init; }

	/// <summary>Gets the session average heart rate in beats per minute.</summary>
	public int? AvgHrBpm { get; init; }

	/// <summary>Gets the session average power in watts.</summary>
	public int? AvgPowerW { get; init; }

	/// <summary>Gets the average power divided by the average heart rate.</summary>
	public decimal? WPerBpm { get; init; }
}
