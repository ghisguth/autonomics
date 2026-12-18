namespace Autonomics.Models;

/// <summary>One working set of the advice's session, as the FIT file holds it.</summary>
public sealed class StrengthAdviceSetDto
{
	/// <summary>Gets the repetitions; a working set always has at least one.</summary>
	public required int Reps { get; init; }

	/// <summary>Gets the weight in kilograms, or <see langword="null"/> for a bodyweight set.</summary>
	public decimal? WeightKg { get; init; }
}
