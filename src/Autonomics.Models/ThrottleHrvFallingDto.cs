namespace Autonomics.Models;

/// <summary>
/// The non-voting HRV-falling signal of a Readiness Throttle day: whether the 7-day HRV average slid toward the floor
/// before it crossed it, holding intervals on a Green day without ever voting or turning the day Red.
/// </summary>
public sealed class ThrottleHrvFallingDto
{
	/// <summary>Gets the verdict of the HRV-falling rule.</summary>
	public required ThrottleVerdict Verdict { get; init; }

	/// <summary>
	/// Gets the 7-day HRV average ending <see cref="ThrottleSettings.HrvFallingDays"/> days before the judged day;
	/// <see langword="null"/> when that window has no value.
	/// </summary>
	public double? PreviousValue { get; init; }

	/// <summary>
	/// Gets the drop the rule requires: <see cref="ThrottleSettings.HrvFallingSdMultiplier"/> times the baseline window's
	/// sample standard deviation; <see langword="null"/> under <see cref="ThrottleSettings.MinimumBaselineDays"/> values.
	/// </summary>
	public double? DropThreshold { get; init; }

	/// <summary>Gets the judged day's own HRV (<c>hrvLastNightMs</c>); <see langword="null"/> when the day has no row or no value.</summary>
	public double? LastNightMs { get; init; }
}
