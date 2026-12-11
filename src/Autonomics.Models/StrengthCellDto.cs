namespace Autonomics.Models;

/// <summary>An exercise in one session of a routine.</summary>
public sealed class StrengthCellDto
{
	/// <summary>Gets the Garmin activity id of the session (the key; two sessions may share a day).</summary>
	public required long ActivityId { get; init; }

	/// <summary>Gets a value saying whether the session logged the exercise.</summary>
	public required bool Performed { get; init; }

	/// <summary>Gets the heaviest weight in kilograms (1 decimal); <see langword="null"/> when performed with body weight only, or not performed.</summary>
	public decimal? MaxWeightKg { get; init; }

	/// <summary>Gets the tonnage in kilograms (1 decimal); <see langword="null"/> without a positive volume.</summary>
	public decimal? VolumeKg { get; init; }

	/// <summary>Gets the sets logged for the exercise in the session, summed over its entries; <see langword="null"/> when no entry has a count.</summary>
	public int? Sets { get; init; }

	/// <summary>Gets the reps logged for the exercise in the session, summed over its entries; <see langword="null"/> when no entry has a count.</summary>
	public int? Reps { get; init; }

	/// <summary>Gets a value saying whether the weight is a unit-slip outlier of the exercise within the requested range, left out of the thirds.</summary>
	public required bool Outlier { get; init; }
}
