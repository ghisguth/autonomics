using System;

namespace Autonomics.Storage.Entities;

/// <summary>A row of <c>hr_zone_profiles</c> (docs/architecture/DATA-MODEL.md §5).</summary>
public sealed class HrZoneProfileEntity
{
	/// <summary>Gets or sets the profile id (<c>bigserial</c>).</summary>
	public long Id { get; set; }

	/// <summary>Gets or sets the first local calendar day the profile is in force (unique).</summary>
	public DateOnly ValidFrom { get; set; }

	/// <summary>Gets or sets the maximum heart rate in beats per minute.</summary>
	public int MaxHrBpm { get; set; }

	/// <summary>Gets or sets the resting heart rate in beats per minute.</summary>
	public int RestingHrBpm { get; set; }

	/// <summary>Gets or sets the lower bound of zone 1.</summary>
	public int Z1Floor { get; set; }

	/// <summary>Gets or sets the lower bound of zone 2.</summary>
	public int Z2Floor { get; set; }

	/// <summary>Gets or sets the lower bound of zone 3.</summary>
	public int Z3Floor { get; set; }

	/// <summary>Gets or sets the lower bound of zone 4.</summary>
	public int Z4Floor { get; set; }

	/// <summary>Gets or sets the lower bound of zone 5.</summary>
	public int Z5Floor { get; set; }

	/// <summary>Gets or sets how the floors were made, as its wire value (<c>percent_max</c>, <c>hrr</c>, <c>garmin</c>).</summary>
	public required string Method { get; set; }

	/// <summary>Gets or sets an optional free-text note.</summary>
	public string? Note { get; set; }
}
