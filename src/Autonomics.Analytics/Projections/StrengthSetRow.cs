namespace Autonomics.Analytics.Projections;

/// <summary>One projected row of <c>strength_sets</c>: a <c>summarizedExerciseSets</c> entry, weights in kilograms.</summary>
public sealed record StrengthSetRow
{
	/// <summary>Gets the 0-based position of the entry in the array.</summary>
	public required int Ordinal { get; init; }

	/// <summary>Gets the Garmin category, verbatim.</summary>
	public string? Category { get; init; }

	/// <summary>Gets the Garmin sub category, verbatim.</summary>
	public string? SubCategory { get; init; }

	/// <summary>Gets the normalised exercise name.</summary>
	public required string Exercise { get; init; }

	/// <summary>Gets the number of sets.</summary>
	public int? Sets { get; init; }

	/// <summary>Gets the number of repetitions.</summary>
	public int? Reps { get; init; }

	/// <summary>Gets the heaviest weight in kilograms; null when the entry has no load.</summary>
	public decimal? MaxWeightKg { get; init; }

	/// <summary>Gets the tonnage in kilograms; null when the entry has no load.</summary>
	public decimal? VolumeKg { get; init; }

	/// <summary>Gets the version of the projector that produced the row.</summary>
	public required int ProjectorVersion { get; init; }
}
