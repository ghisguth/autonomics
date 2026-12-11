using System;

namespace Autonomics.Analytics;

/// <summary>One scale reading with a weight, as the weight trend reads it.</summary>
public sealed class WeightReading
{
	/// <summary>Gets the local instant of the reading, as written in the CSV (no offset).</summary>
	public required DateTime MeasuredLocal { get; init; }

	/// <summary>Gets the weight in kg.</summary>
	public required decimal WeightKg { get; init; }
}
