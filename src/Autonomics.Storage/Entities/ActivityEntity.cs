using System;

namespace Autonomics.Storage.Entities;

/// <summary>A row of <c>activities</c>: one Garmin activity projected from <c>garmin_activity_raw</c> and its FIT scalars (DATA-MODEL.md §4). A value is <see langword="null"/> when the sources do not support it.</summary>
public sealed class ActivityEntity
{
	/// <summary>Gets or sets the Garmin activity id.</summary>
	public long ActivityId { get; set; }

	/// <summary>Gets or sets the local start time (no zone).</summary>
	public DateTime StartTimeLocal { get; set; }

	/// <summary>Gets or sets the date part of <see cref="StartTimeLocal"/>.</summary>
	public DateOnly Date { get; set; }

	/// <summary>Gets or sets <c>type_key</c>.</summary>
	public string? TypeKey { get; set; }

	/// <summary>Gets or sets <c>name</c>.</summary>
	public string? Name { get; set; }

	/// <summary>Gets or sets <c>distance_m</c>.</summary>
	public decimal? DistanceM { get; set; }

	/// <summary>Gets or sets <c>duration_s</c>, the timer duration.</summary>
	public decimal? DurationS { get; set; }

	/// <summary>Gets or sets <c>moving_s</c>.</summary>
	public decimal? MovingS { get; set; }

	/// <summary>Gets or sets <c>elevation_gain_m</c>.</summary>
	public decimal? ElevationGainM { get; set; }

	/// <summary>Gets or sets <c>avg_speed_mps</c>.</summary>
	public decimal? AvgSpeedMps { get; set; }

	/// <summary>Gets or sets <c>training_load</c>.</summary>
	public decimal? TrainingLoad { get; set; }

	/// <summary>Gets or sets <c>aerobic_te</c>.</summary>
	public decimal? AerobicTe { get; set; }

	/// <summary>Gets or sets <c>anaerobic_te</c>.</summary>
	public decimal? AnaerobicTe { get; set; }

	/// <summary>Gets or sets <c>avg_respiration</c>.</summary>
	public decimal? AvgRespiration { get; set; }

	/// <summary>Gets or sets <c>avg_hr_bpm</c>.</summary>
	public int? AvgHrBpm { get; set; }

	/// <summary>Gets or sets <c>max_hr_bpm</c>.</summary>
	public int? MaxHrBpm { get; set; }

	/// <summary>Gets or sets <c>avg_power_w</c>.</summary>
	public int? AvgPowerW { get; set; }

	/// <summary>Gets or sets <c>w_per_bpm</c>.</summary>
	public decimal? WPerBpm { get; set; }

	/// <summary>Gets or sets <c>decoupling_percent</c>.</summary>
	public decimal? DecouplingPercent { get; set; }

	/// <summary>Gets or sets <c>fastest_1k_s</c>.</summary>
	public decimal? Fastest1kS { get; set; }

	/// <summary>Gets or sets <c>fastest_5k_s</c>.</summary>
	public decimal? Fastest5kS { get; set; }

	/// <summary>Gets or sets where the heart rate came from: <c>strap</c>, <c>optical</c> or <c>unknown</c>.</summary>
	public required string HrSource { get; set; }

	/// <summary>Gets or sets the id of the zone profile the zone seconds were computed against.</summary>
	public long? ZoneProfileId { get; set; }

	/// <summary>Gets or sets <c>z1_s</c>.</summary>
	public int? Z1S { get; set; }

	/// <summary>Gets or sets <c>z2_s</c>.</summary>
	public int? Z2S { get; set; }

	/// <summary>Gets or sets <c>z3_s</c>.</summary>
	public int? Z3S { get; set; }

	/// <summary>Gets or sets <c>z4_s</c>.</summary>
	public int? Z4S { get; set; }

	/// <summary>Gets or sets <c>z5_s</c>.</summary>
	public int? Z5S { get; set; }

	/// <summary>Gets or sets <c>cadence_lock_excluded_s</c>: seconds held out of the zones and the decoupling as cadence lock; null without a FIT file or for a treadmill run.</summary>
	public int? CadenceLockExcludedS { get; set; }

	/// <summary>Gets or sets the workout type of a run (wire name, e.g. <c>longZ2</c>); null for an activity that is not a run.</summary>
	public string? WorkoutType { get; set; }

	/// <summary>Gets or sets the name of the rule that gave <see cref="WorkoutType"/>; null when none matched.</summary>
	public string? WorkoutRule { get; set; }

	/// <summary>Gets or sets the sha256 of the zip the FIT scalars were read from; null without a stored file.</summary>
	public string? FitSha256 { get; set; }

	/// <summary>Gets or sets the version of the FIT extraction rules that produced the scalars; null without a stored file.</summary>
	public int? FitVersion { get; set; }

	/// <summary>Gets or sets the version of the projector that produced the row.</summary>
	public int ProjectorVersion { get; set; }

	/// <summary>Gets or sets when the run projected the row (UTC, offset zero).</summary>
	public DateTimeOffset ProjectedAt { get; set; }
}
