namespace Autonomics.Models;

/// <summary>The personal targets (stored in <c>app_settings.targets</c>); all null until the user sets them.</summary>
public sealed class TargetSettings
{
	/// <summary>Gets the lower edge of the weight band in kilograms.</summary>
	public double? WeightMinKg { get; init; }

	/// <summary>Gets the upper edge of the weight band in kilograms.</summary>
	public double? WeightMaxKg { get; init; }

	/// <summary>Gets the lean-mass floor in kilograms.</summary>
	public double? LeanMassFloorKg { get; init; }

	/// <summary>Gets the planned quality runs (threshold or intervals) per week; 0 switches the slot off. Valid 0 to 7.</summary>
	public int PlannedQualityRunsPerWeek { get; init; } = 1;

	/// <summary>Gets the planned compliant long runs per week; 0 switches the slot off. Valid 0 to 7.</summary>
	public int PlannedLongRunsPerWeek { get; init; } = 1;

	/// <summary>Gets the minimum strength sessions per week that meets the template; 0 switches the slot off. Valid 0 to 7.</summary>
	public int PlannedStrengthSessionsMin { get; init; } = 2;

	/// <summary>Gets the planned strength sessions per week; must be at least <see cref="PlannedStrengthSessionsMin"/>. Valid 0 to 7.</summary>
	public int PlannedStrengthSessionsPerWeek { get; init; } = 3;
}
