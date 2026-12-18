using System;

namespace Autonomics.Models;

/// <summary>One run of a like-for-like table. A value is <see langword="null"/> when the sources do not support it, never 0; the activity name is not exposed.</summary>
public sealed class RunComparisonSessionDto
{
	/// <summary>Gets the Garmin activity id.</summary>
	public required long ActivityId { get; init; }

	/// <summary>Gets the local day.</summary>
	public required DateOnly Date { get; init; }

	/// <summary>Gets the Garmin type key.</summary>
	public string? TypeKey { get; init; }

	/// <summary>Gets the name of the classification rule that gave the workout type; <see langword="null"/> when none matched.</summary>
	public string? WorkoutRule { get; init; }

	/// <summary>Gets where the heart rate came from: <c>strap</c>, <c>optical</c> or <c>unknown</c>.</summary>
	public required string HrSource { get; init; }

	/// <summary>Gets whether the heart rate source warns on a hard session: an intervals, threshold or VO2 max run recorded without a chest strap.</summary>
	public required bool HrSourceFlagged { get; init; }

	/// <summary>Gets the distance in kilometres (2 decimals).</summary>
	public decimal? DistanceKm { get; init; }

	/// <summary>Gets the moving time, else the elapsed time, in whole seconds.</summary>
	public decimal? DurationS { get; init; }

	/// <summary>Gets the average pace in seconds per kilometre (1 decimal).</summary>
	public decimal? AvgPaceSPerKm { get; init; }

	/// <summary>Gets the fastest kilometre in seconds (1 decimal).</summary>
	public decimal? Fastest1kS { get; init; }

	/// <summary>Gets the fastest 5 km in seconds (1 decimal).</summary>
	public decimal? Fastest5kS { get; init; }

	/// <summary>Gets the average heart rate.</summary>
	public int? AvgHrBpm { get; init; }

	/// <summary>Gets the maximum heart rate.</summary>
	public int? MaxHrBpm { get; init; }

	/// <summary>Gets the minutes in zone 4 (1 decimal); <see langword="null"/> without zone seconds.</summary>
	public decimal? Z4Min { get; init; }

	/// <summary>Gets the average respiration rate (1 decimal).</summary>
	public decimal? AvgRespiration { get; init; }

	/// <summary>Gets the average power in watts.</summary>
	public int? AvgPowerW { get; init; }

	/// <summary>Gets the watts per heartbeat per minute (2 decimals).</summary>
	public decimal? WPerBpm { get; init; }

	/// <summary>Gets the aerobic decoupling in percent (2 decimals).</summary>
	public decimal? DecouplingPercent { get; init; }

	/// <summary>Gets the minutes held out of the zones and the decoupling as cadence lock (1 decimal); null when nothing was excluded.</summary>
	public decimal? CadenceLockExcludedMin { get; init; }

	/// <summary>Gets the planned-Z2 compliance flag ("planned Z2, avg HR 138 bpm (limit 130)", "planned Z2, Z4 12.5 min (limit 5)", or both) for a long Z2 run over the coach's ceiling; null for a compliant run or any other type.</summary>
	public string? Z2ComplianceFlag { get; init; }

	/// <summary>Gets the training load (1 decimal).</summary>
	public decimal? TrainingLoad { get; init; }
}
