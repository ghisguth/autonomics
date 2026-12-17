namespace Autonomics.Analytics.Projections;

/// <summary>The scalars of an activity's FIT file as the projector takes them (a copy of the Garmin layer's, which Analytics may not reference). Null means the file does not support the value.</summary>
public sealed record FitValues
{
	/// <summary>Gets where the heart rate came from, as stored: <c>strap</c>, <c>optical</c> or <c>unknown</c>.</summary>
	public required string HrSource { get; init; }

	/// <summary>Gets whether the session is a treadmill run; the projection hides its decoupling and never filters its pace.</summary>
	public bool IsTreadmill { get; init; }

	/// <summary>Gets the seconds held out of the zones and the decoupling as cadence lock; null for a treadmill run or without exclusions.</summary>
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
