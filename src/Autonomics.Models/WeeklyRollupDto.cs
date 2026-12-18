using System;

namespace Autonomics.Models;

/// <summary>One week of a range, clipped to the range: the covered days say how much of the week the numbers describe.</summary>
public sealed class WeeklyRollupDto
{
	/// <summary>Gets the Monday of the week.</summary>
	public required DateOnly WeekStart { get; init; }

	/// <summary>Gets the first covered day (the Monday, or the range start in the first week).</summary>
	public required DateOnly From { get; init; }

	/// <summary>Gets the last covered day (the Sunday, or the range end in the last week).</summary>
	public required DateOnly To { get; init; }

	/// <summary>Gets the covered days.</summary>
	public required int Days { get; init; }

	/// <summary>Gets the covered days that have a <c>daily_wellness</c> row.</summary>
	public required int DaysWithData { get; init; }

	/// <summary>Gets the daily wellness aggregates.</summary>
	public required WeeklyWellnessDto Wellness { get; init; }

	/// <summary>Gets the training aggregates.</summary>
	public required WeeklyTrainingDto Training { get; init; }

	/// <summary>Gets how the week did against the weekly template, or <see langword="null"/> while the week is in progress or clipped: an unscored week is never a missed template.</summary>
	public WeeklyAdherenceDto? Adherence { get; init; }

	/// <summary>Gets the last body value of the week.</summary>
	public required WeeklyBodyDto Body { get; init; }
}
