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
}
