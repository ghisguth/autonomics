namespace Autonomics.Models;

/// <summary>The last non-missing scale and tape value of a week, by reading time; each is null when the week has none (a column is taken on its own).</summary>
public sealed class WeeklyBodyDto
{
	/// <summary>Gets the last WeightKg of the week, at the column's scale.</summary>
	public decimal? WeightKg { get; init; }

	/// <summary>Gets the last Bmi of the week, at the column's scale.</summary>
	public decimal? Bmi { get; init; }

	/// <summary>Gets the last BodyFatPercent of the week, at the column's scale.</summary>
	public decimal? BodyFatPercent { get; init; }

	/// <summary>Gets the last FatFreeKg of the week, at the column's scale.</summary>
	public decimal? FatFreeKg { get; init; }

	/// <summary>Gets the last SubcutaneousFatPercent of the week, at the column's scale.</summary>
	public decimal? SubcutaneousFatPercent { get; init; }

	/// <summary>Gets the last VisceralFat of the week, at the column's scale.</summary>
	public decimal? VisceralFat { get; init; }

	/// <summary>Gets the last BodyWaterPercent of the week, at the column's scale.</summary>
	public decimal? BodyWaterPercent { get; init; }

	/// <summary>Gets the last SkeletalMusclePercent of the week, at the column's scale.</summary>
	public decimal? SkeletalMusclePercent { get; init; }

	/// <summary>Gets the last MuscleMassKg of the week, at the column's scale.</summary>
	public decimal? MuscleMassKg { get; init; }

	/// <summary>Gets the last BoneMassKg of the week, at the column's scale.</summary>
	public decimal? BoneMassKg { get; init; }

	/// <summary>Gets the last ProteinPercent of the week, at the column's scale.</summary>
	public decimal? ProteinPercent { get; init; }

	/// <summary>Gets the last BmrKcal of the week, at the column's scale.</summary>
	public decimal? BmrKcal { get; init; }

	/// <summary>Gets the last MetabolicAge of the week, at the column's scale.</summary>
	public decimal? MetabolicAge { get; init; }

	/// <summary>Gets the last NeckCm of the week, at the column's scale.</summary>
	public decimal? NeckCm { get; init; }

	/// <summary>Gets the last ShoulderCm of the week, at the column's scale.</summary>
	public decimal? ShoulderCm { get; init; }

	/// <summary>Gets the last ChestCm of the week, at the column's scale.</summary>
	public decimal? ChestCm { get; init; }

	/// <summary>Gets the last WaistCm of the week, at the column's scale.</summary>
	public decimal? WaistCm { get; init; }

	/// <summary>Gets the last AbdomenCm of the week, at the column's scale.</summary>
	public decimal? AbdomenCm { get; init; }

	/// <summary>Gets the last HipCm of the week, at the column's scale.</summary>
	public decimal? HipCm { get; init; }

	/// <summary>Gets the last BicepsLeftCm of the week, at the column's scale.</summary>
	public decimal? BicepsLeftCm { get; init; }

	/// <summary>Gets the last BicepsRightCm of the week, at the column's scale.</summary>
	public decimal? BicepsRightCm { get; init; }

	/// <summary>Gets the last ThighLeftCm of the week, at the column's scale.</summary>
	public decimal? ThighLeftCm { get; init; }

	/// <summary>Gets the last ThighRightCm of the week, at the column's scale.</summary>
	public decimal? ThighRightCm { get; init; }

	/// <summary>Gets the last CalfLeftCm of the week, at the column's scale.</summary>
	public decimal? CalfLeftCm { get; init; }

	/// <summary>Gets the last CalfRightCm of the week, at the column's scale.</summary>
	public decimal? CalfRightCm { get; init; }

	/// <summary>Gets the last WaistHipRatio of the week, at the column's scale.</summary>
	public decimal? WaistHipRatio { get; init; }
}
