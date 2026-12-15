using System;

namespace Autonomics.Analytics;

/// <summary>One scale reading for the goal evaluation: a weight and, when the file carries it, a fat-free mass (docs/architecture/ANALYTICS.md §11).</summary>
public sealed class BodyGoalReading
{
	/// <summary>Gets the local instant of the reading, as written in the CSV (no offset).</summary>
	public required DateTime MeasuredLocal { get; init; }

	/// <summary>Gets the weight in kg.</summary>
	public required decimal WeightKg { get; init; }

	/// <summary>Gets the fat-free mass in kg, or <see langword="null"/> when the reading has none.</summary>
	public decimal? FatFreeKg { get; init; }
}
