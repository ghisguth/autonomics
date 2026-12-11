using System;

namespace Autonomics.Models;

/// <summary>One FitIndex scale or tape reading of <c>body_measurements</c> (<c>GET /api/body</c>); a value the file marks missing is <see langword="null"/>.</summary>
public sealed class BodyMeasurementDto
{
	/// <summary>Gets the reading kind.</summary>
	public required FitIndexKind Kind { get; init; }

	/// <summary>Gets the time of measurement as written in the CSV, local, no offset.</summary>
	public required DateTime MeasuredLocal { get; init; }

	/// <summary>Gets the position among different readings of one second: 0 unless there are several.</summary>
	public required int Seq { get; init; }

	/// <summary>Gets the date part of <see cref="MeasuredLocal"/>.</summary>
	public required DateOnly Date { get; init; }

	/// <summary>Gets the <c>weight_kg</c> value.</summary>
	public decimal? WeightKg { get; init; }

	/// <summary>Gets the <c>bmi</c> value.</summary>
	public decimal? Bmi { get; init; }

	/// <summary>Gets the <c>body_fat_percent</c> value.</summary>
	public decimal? BodyFatPercent { get; init; }

	/// <summary>Gets the <c>fat_free_kg</c> value.</summary>
	public decimal? FatFreeKg { get; init; }

	/// <summary>Gets the <c>subcutaneous_fat_percent</c> value.</summary>
	public decimal? SubcutaneousFatPercent { get; init; }

	/// <summary>Gets the <c>visceral_fat</c> value.</summary>
	public decimal? VisceralFat { get; init; }

	/// <summary>Gets the <c>body_water_percent</c> value.</summary>
	public decimal? BodyWaterPercent { get; init; }

	/// <summary>Gets the <c>skeletal_muscle_percent</c> value.</summary>
	public decimal? SkeletalMusclePercent { get; init; }

	/// <summary>Gets the <c>muscle_mass_kg</c> value.</summary>
	public decimal? MuscleMassKg { get; init; }

	/// <summary>Gets the <c>bone_mass_kg</c> value.</summary>
	public decimal? BoneMassKg { get; init; }

	/// <summary>Gets the <c>protein_percent</c> value.</summary>
	public decimal? ProteinPercent { get; init; }

	/// <summary>Gets the <c>bmr_kcal</c> value.</summary>
	public decimal? BmrKcal { get; init; }

	/// <summary>Gets the <c>metabolic_age</c> value.</summary>
	public decimal? MetabolicAge { get; init; }

	/// <summary>Gets the <c>neck_cm</c> value.</summary>
	public decimal? NeckCm { get; init; }

	/// <summary>Gets the <c>shoulder_cm</c> value.</summary>
	public decimal? ShoulderCm { get; init; }

	/// <summary>Gets the <c>chest_cm</c> value.</summary>
	public decimal? ChestCm { get; init; }

	/// <summary>Gets the <c>waist_cm</c> value.</summary>
	public decimal? WaistCm { get; init; }

	/// <summary>Gets the <c>abdomen_cm</c> value.</summary>
	public decimal? AbdomenCm { get; init; }

	/// <summary>Gets the <c>hip_cm</c> value.</summary>
	public decimal? HipCm { get; init; }

	/// <summary>Gets the <c>biceps_left_cm</c> value.</summary>
	public decimal? BicepsLeftCm { get; init; }

	/// <summary>Gets the <c>biceps_right_cm</c> value.</summary>
	public decimal? BicepsRightCm { get; init; }

	/// <summary>Gets the <c>thigh_left_cm</c> value.</summary>
	public decimal? ThighLeftCm { get; init; }

	/// <summary>Gets the <c>thigh_right_cm</c> value.</summary>
	public decimal? ThighRightCm { get; init; }

	/// <summary>Gets the <c>calf_left_cm</c> value.</summary>
	public decimal? CalfLeftCm { get; init; }

	/// <summary>Gets the <c>calf_right_cm</c> value.</summary>
	public decimal? CalfRightCm { get; init; }

	/// <summary>Gets the <c>waist_hip_ratio</c> value.</summary>
	public decimal? WaistHipRatio { get; init; }

	/// <summary>Gets the smoothed weight in kg at this reading (docs/architecture/ANALYTICS.md §10): <see langword="null"/> on tape readings and scale readings without a weight.</summary>
	public decimal? WeightTrendKg { get; init; }
}
