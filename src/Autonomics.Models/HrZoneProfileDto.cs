using System;

namespace Autonomics.Models;

/// <summary>
/// One row of the HR zone profile history. Zone n spans <c>[zn floor, zn+1 floor)</c>, zone 5 is open-ended and below
/// <see cref="Z1Floor"/> there is no zone.
/// </summary>
public sealed class HrZoneProfileDto
{
	/// <summary>Gets the profile id.</summary>
	public required long Id { get; init; }

	/// <summary>Gets the first local calendar day the profile is in force.</summary>
	public required DateOnly ValidFrom { get; init; }

	/// <summary>Gets how the floors were made.</summary>
	public required HrZoneMethod Method { get; init; }

	/// <summary>Gets the maximum heart rate in beats per minute.</summary>
	public required int MaxHrBpm { get; init; }

	/// <summary>Gets the resting heart rate in beats per minute.</summary>
	public required int RestingHrBpm { get; init; }

	/// <summary>Gets the lower bound of zone 1 in beats per minute.</summary>
	public required int Z1Floor { get; init; }

	/// <summary>Gets the lower bound of zone 2 in beats per minute.</summary>
	public required int Z2Floor { get; init; }

	/// <summary>Gets the lower bound of zone 3 in beats per minute.</summary>
	public required int Z3Floor { get; init; }

	/// <summary>Gets the lower bound of zone 4 in beats per minute.</summary>
	public required int Z4Floor { get; init; }

	/// <summary>Gets the lower bound of zone 5 in beats per minute.</summary>
	public required int Z5Floor { get; init; }

	/// <summary>Gets an optional free-text note.</summary>
	public string? Note { get; init; }
}
