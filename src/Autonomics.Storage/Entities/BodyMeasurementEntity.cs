using System;

namespace Autonomics.Storage.Entities;

/// <summary>A row of <c>body_measurements</c>: one FitIndex reading projected from <c>fitindex_uploads</c> (DATA-MODEL.md §4). A value is <see langword="null"/> when the file marks it missing.</summary>
public sealed class BodyMeasurementEntity
{
	/// <summary>Gets or sets the reading kind, <c>scale</c> or <c>tape</c> (key part 1).</summary>
	public required string Kind { get; set; }

	/// <summary>Gets or sets the time of measurement as written in the CSV, local, no zone (key part 2).</summary>
	public DateTime MeasuredLocal { get; set; }

	/// <summary>Gets or sets the position among different readings of one second: 0 unless there are several (key part 3).</summary>
	public int Seq { get; set; }

	/// <summary>Gets or sets the date part of <see cref="MeasuredLocal"/>.</summary>
	public DateOnly Date { get; set; }

	/// <summary>Gets or sets the id of the upload whose values the row carries.</summary>
	public long UploadId { get; set; }

	/// <summary>Gets or sets <c>weight_kg</c>.</summary>
	public decimal? WeightKg { get; set; }

	/// <summary>Gets or sets <c>bmi</c>.</summary>
	public decimal? Bmi { get; set; }

	/// <summary>Gets or sets <c>body_fat_percent</c>.</summary>
	public decimal? BodyFatPercent { get; set; }

	/// <summary>Gets or sets <c>fat_free_kg</c>.</summary>
	public decimal? FatFreeKg { get; set; }

	/// <summary>Gets or sets <c>subcutaneous_fat_percent</c>.</summary>
	public decimal? SubcutaneousFatPercent { get; set; }

	/// <summary>Gets or sets <c>visceral_fat</c>.</summary>
	public decimal? VisceralFat { get; set; }

	/// <summary>Gets or sets <c>body_water_percent</c>.</summary>
	public decimal? BodyWaterPercent { get; set; }

	/// <summary>Gets or sets <c>skeletal_muscle_percent</c>.</summary>
	public decimal? SkeletalMusclePercent { get; set; }

	/// <summary>Gets or sets <c>muscle_mass_kg</c>.</summary>
	public decimal? MuscleMassKg { get; set; }

	/// <summary>Gets or sets <c>bone_mass_kg</c>.</summary>
	public decimal? BoneMassKg { get; set; }

	/// <summary>Gets or sets <c>protein_percent</c>.</summary>
	public decimal? ProteinPercent { get; set; }

	/// <summary>Gets or sets <c>bmr_kcal</c>.</summary>
	public decimal? BmrKcal { get; set; }

	/// <summary>Gets or sets <c>metabolic_age</c>.</summary>
	public decimal? MetabolicAge { get; set; }

	/// <summary>Gets or sets <c>neck_cm</c>.</summary>
	public decimal? NeckCm { get; set; }

	/// <summary>Gets or sets <c>shoulder_cm</c>.</summary>
	public decimal? ShoulderCm { get; set; }

	/// <summary>Gets or sets <c>chest_cm</c>.</summary>
	public decimal? ChestCm { get; set; }

	/// <summary>Gets or sets <c>waist_cm</c>.</summary>
	public decimal? WaistCm { get; set; }

	/// <summary>Gets or sets <c>abdomen_cm</c>.</summary>
	public decimal? AbdomenCm { get; set; }

	/// <summary>Gets or sets <c>hip_cm</c>.</summary>
	public decimal? HipCm { get; set; }

	/// <summary>Gets or sets <c>biceps_left_cm</c>.</summary>
	public decimal? BicepsLeftCm { get; set; }

	/// <summary>Gets or sets <c>biceps_right_cm</c>.</summary>
	public decimal? BicepsRightCm { get; set; }

	/// <summary>Gets or sets <c>thigh_left_cm</c>.</summary>
	public decimal? ThighLeftCm { get; set; }

	/// <summary>Gets or sets <c>thigh_right_cm</c>.</summary>
	public decimal? ThighRightCm { get; set; }

	/// <summary>Gets or sets <c>calf_left_cm</c>.</summary>
	public decimal? CalfLeftCm { get; set; }

	/// <summary>Gets or sets <c>calf_right_cm</c>.</summary>
	public decimal? CalfRightCm { get; set; }

	/// <summary>Gets or sets <c>waist_hip_ratio</c>.</summary>
	public decimal? WaistHipRatio { get; set; }

	/// <summary>Gets or sets the version of the projector that produced the row.</summary>
	public int ProjectorVersion { get; set; }

	/// <summary>Gets or sets when the run projected the row (UTC, offset zero).</summary>
	public DateTimeOffset ProjectedAt { get; set; }
}
