using System;

using Autonomics.Models;

namespace Autonomics.Analytics.Projections;

/// <summary>
/// One timestamped reading of a FitIndex CSV (ANALYTICS.md §2). A scale reading fills the scale columns and a tape reading the
/// tape columns; a cell the file marks missing (<c>--</c> or empty) is <see langword="null"/>.
/// </summary>
public record FitIndexReading
{
	/// <summary>Gets the kind of the file the reading came from.</summary>
	public required FitIndexKind Kind { get; init; }

	/// <summary>Gets the time of measurement as written in the CSV: local, no zone (<see cref="DateTimeKind.Unspecified"/>).</summary>
	public required DateTime MeasuredLocal { get; init; }

	/// <summary>Gets the weight, kg.</summary>
	public decimal? WeightKg { get; init; }

	/// <summary>Gets the body mass index.</summary>
	public decimal? Bmi { get; init; }

	/// <summary>Gets the body fat share, percent.</summary>
	public decimal? BodyFatPercent { get; init; }

	/// <summary>Gets the fat-free body weight, kg.</summary>
	public decimal? FatFreeKg { get; init; }

	/// <summary>Gets the subcutaneous fat share, percent.</summary>
	public decimal? SubcutaneousFatPercent { get; init; }

	/// <summary>Gets the visceral fat rating.</summary>
	public decimal? VisceralFat { get; init; }

	/// <summary>Gets the body water share, percent.</summary>
	public decimal? BodyWaterPercent { get; init; }

	/// <summary>Gets the skeletal muscle share, percent.</summary>
	public decimal? SkeletalMusclePercent { get; init; }

	/// <summary>Gets the muscle mass, kg.</summary>
	public decimal? MuscleMassKg { get; init; }

	/// <summary>Gets the bone mass, kg.</summary>
	public decimal? BoneMassKg { get; init; }

	/// <summary>Gets the protein share, percent.</summary>
	public decimal? ProteinPercent { get; init; }

	/// <summary>Gets the basal metabolic rate, kcal.</summary>
	public decimal? BmrKcal { get; init; }

	/// <summary>Gets the metabolic age, years.</summary>
	public decimal? MetabolicAge { get; init; }

	/// <summary>Gets the neck circumference, cm.</summary>
	public decimal? NeckCm { get; init; }

	/// <summary>Gets the shoulder circumference, cm.</summary>
	public decimal? ShoulderCm { get; init; }

	/// <summary>Gets the chest circumference, cm.</summary>
	public decimal? ChestCm { get; init; }

	/// <summary>Gets the waist circumference, cm.</summary>
	public decimal? WaistCm { get; init; }

	/// <summary>Gets the abdomen circumference, cm.</summary>
	public decimal? AbdomenCm { get; init; }

	/// <summary>Gets the hip circumference, cm.</summary>
	public decimal? HipCm { get; init; }

	/// <summary>Gets the left biceps circumference, cm.</summary>
	public decimal? BicepsLeftCm { get; init; }

	/// <summary>Gets the right biceps circumference, cm.</summary>
	public decimal? BicepsRightCm { get; init; }

	/// <summary>Gets the left thigh circumference, cm.</summary>
	public decimal? ThighLeftCm { get; init; }

	/// <summary>Gets the right thigh circumference, cm.</summary>
	public decimal? ThighRightCm { get; init; }

	/// <summary>Gets the left calf circumference, cm.</summary>
	public decimal? CalfLeftCm { get; init; }

	/// <summary>Gets the right calf circumference, cm.</summary>
	public decimal? CalfRightCm { get; init; }

	/// <summary>Gets the waist-hip ratio.</summary>
	public decimal? WaistHipRatio { get; init; }
}
