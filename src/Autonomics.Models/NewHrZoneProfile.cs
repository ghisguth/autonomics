using System;

namespace Autonomics.Models;

/// <summary>The body of <c>POST /api/settings/hr-zones</c>: floors are derived from <see cref="Method"/> unless all five are given.</summary>
public sealed class NewHrZoneProfile
{
	/// <summary>Gets the first local calendar day the profile is in force; it must be after the newest profile's.</summary>
	public required DateOnly ValidFrom { get; init; }

	/// <summary>Gets how the floors are made; <see cref="HrZoneMethod.Garmin"/> needs all five floors.</summary>
	public required HrZoneMethod Method { get; init; }

	/// <summary>Gets the maximum heart rate in beats per minute.</summary>
	public required int MaxHrBpm { get; init; }

	/// <summary>Gets the resting heart rate in beats per minute; it must be below the maximum.</summary>
	public required int RestingHrBpm { get; init; }

	/// <summary>Gets the lower bound of zone 1, or <see langword="null"/> to derive it.</summary>
	public int? Z1Floor { get; init; }

	/// <summary>Gets the lower bound of zone 2, or <see langword="null"/> to derive it.</summary>
	public int? Z2Floor { get; init; }

	/// <summary>Gets the lower bound of zone 3, or <see langword="null"/> to derive it.</summary>
	public int? Z3Floor { get; init; }

	/// <summary>Gets the lower bound of zone 4, or <see langword="null"/> to derive it.</summary>
	public int? Z4Floor { get; init; }

	/// <summary>Gets the lower bound of zone 5, or <see langword="null"/> to derive it.</summary>
	public int? Z5Floor { get; init; }

	/// <summary>Gets an optional free-text note.</summary>
	public string? Note { get; init; }
}
