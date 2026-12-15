namespace Autonomics.Models;

/// <summary>One working set of a strength session detail, as the FIT file holds it.</summary>
public sealed class ActivityStrengthSetDto
{
	/// <summary>Gets the position of the set within its exercise, from 1.</summary>
	public required int SetNumber { get; init; }

	/// <summary>Gets the repetitions; <see langword="null"/> when the file has none.</summary>
	public int? Reps { get; init; }

	/// <summary>Gets the weight in kilograms (1 decimal); <see langword="null"/> for a missing weight or a bodyweight set.</summary>
	public decimal? WeightKg { get; init; }

	/// <summary>Gets the duration in seconds (1 decimal); <see langword="null"/> when the file has none.</summary>
	public decimal? DurationS { get; init; }

	/// <summary>Gets whether this is the exercise's top set: the greatest weight, then the most repetitions, then the earliest.</summary>
	public required bool TopSet { get; init; }
}
