namespace Autonomics.Models;

/// <summary>One exercise of a strength session (<c>strength_sets</c> entries of one name, summed); a value the entries do not carry is <see langword="null"/>.</summary>
public sealed class ActivityExerciseDto
{
	/// <summary>Gets the normalised exercise name.</summary>
	public required string Exercise { get; init; }

	/// <summary>Gets the number of sets.</summary>
	public int? Sets { get; init; }

	/// <summary>Gets the number of repetitions.</summary>
	public int? Reps { get; init; }

	/// <summary>Gets the heaviest weight in kilograms (1 decimal); <see langword="null"/> for body weight.</summary>
	public decimal? MaxWeightKg { get; init; }
}
