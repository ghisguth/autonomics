namespace Autonomics.Analytics.Strength;

/// <summary>The <c>strength_sets</c> values the progression reads for one exercise entry of a session.</summary>
public sealed class StrengthSetFacts
{
	/// <summary>Gets the Garmin category, verbatim.</summary>
	public string? Category { get; init; }

	/// <summary>Gets the normalised exercise name.</summary>
	public required string Exercise { get; init; }

	/// <summary>Gets the number of sets.</summary>
	public int? Sets { get; init; }

	/// <summary>Gets the number of repetitions.</summary>
	public int? Reps { get; init; }

	/// <summary>Gets the heaviest weight in kilograms; <see langword="null"/> for body weight.</summary>
	public decimal? MaxWeightKg { get; init; }

	/// <summary>Gets the tonnage of the entry in kilograms.</summary>
	public decimal? VolumeKg { get; init; }
}
