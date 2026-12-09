using System;

namespace Autonomics.Models;

/// <summary>The change of a workout type from its first sessions to its latest: the median of the last window minus the median of the first window, per metric.</summary>
public sealed class RunComparisonDeltaDto
{
	/// <summary>Gets the sessions in each window: a third of the sessions from six on, else one.</summary>
	public required int WindowSize { get; init; }

	/// <summary>Gets the day of the first session of the first window.</summary>
	public required DateOnly FirstFrom { get; init; }

	/// <summary>Gets the day of the last session of the first window.</summary>
	public required DateOnly FirstTo { get; init; }

	/// <summary>Gets the day of the first session of the last window.</summary>
	public required DateOnly LastFrom { get; init; }

	/// <summary>Gets the day of the last session of the last window.</summary>
	public required DateOnly LastTo { get; init; }

	/// <summary>Gets the change of the average pace in seconds per kilometre (1 decimal); <see langword="null"/> when a window has no value.</summary>
	public decimal? AvgPaceSPerKm { get; init; }

	/// <summary>Gets the change of the fastest kilometre in seconds (1 decimal).</summary>
	public decimal? Fastest1kS { get; init; }

	/// <summary>Gets the change of the fastest 5 km in seconds (1 decimal).</summary>
	public decimal? Fastest5kS { get; init; }

	/// <summary>Gets the change of the average heart rate (1 decimal).</summary>
	public decimal? AvgHrBpm { get; init; }

	/// <summary>Gets the change of the maximum heart rate (1 decimal).</summary>
	public decimal? MaxHrBpm { get; init; }

	/// <summary>Gets the change of the minutes in zone 4 (1 decimal).</summary>
	public decimal? Z4Min { get; init; }

	/// <summary>Gets the change of the average respiration rate (1 decimal).</summary>
	public decimal? AvgRespiration { get; init; }

	/// <summary>Gets the change of the average power in watts (1 decimal).</summary>
	public decimal? AvgPowerW { get; init; }

	/// <summary>Gets the change of the watts per heartbeat per minute (2 decimals).</summary>
	public decimal? WPerBpm { get; init; }

	/// <summary>Gets the change of the training load (1 decimal).</summary>
	public decimal? TrainingLoad { get; init; }
}
