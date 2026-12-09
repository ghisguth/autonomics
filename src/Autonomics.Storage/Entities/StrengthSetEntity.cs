using System;

namespace Autonomics.Storage.Entities;

/// <summary>A row of <c>strength_sets</c>: one <c>summarizedExerciseSets</c> entry of an activity, with its weights in kilograms (DATA-MODEL.md §4).</summary>
public sealed class StrengthSetEntity
{
	/// <summary>Gets or sets the activity the entry belongs to (key part 1).</summary>
	public long ActivityId { get; set; }

	/// <summary>Gets or sets the 0-based position of the entry in the array (key part 2).</summary>
	public int Ordinal { get; set; }

	/// <summary>Gets or sets the Garmin category, verbatim.</summary>
	public string? Category { get; set; }

	/// <summary>Gets or sets the Garmin sub category, verbatim.</summary>
	public string? SubCategory { get; set; }

	/// <summary>Gets or sets the normalised exercise name.</summary>
	public required string Exercise { get; set; }

	/// <summary>Gets or sets the number of sets.</summary>
	public int? Sets { get; set; }

	/// <summary>Gets or sets the number of repetitions.</summary>
	public int? Reps { get; set; }

	/// <summary>Gets or sets <c>max_weight_kg</c>.</summary>
	public decimal? MaxWeightKg { get; set; }

	/// <summary>Gets or sets <c>volume_kg</c>, the tonnage of the entry in kilograms.</summary>
	public decimal? VolumeKg { get; set; }

	/// <summary>Gets or sets the version of the projector that produced the row.</summary>
	public int ProjectorVersion { get; set; }

	/// <summary>Gets or sets when the run projected the row (UTC, offset zero).</summary>
	public DateTimeOffset ProjectedAt { get; set; }
}
