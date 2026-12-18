using System;

namespace Autonomics.Models;

/// <summary>Where one resolved day sits in the training block calendar: its block, its 1-based week number and wave role, and the re-test countdown.</summary>
public sealed class TrainingCalendarDayDto
{
	/// <summary>Gets the name of the block covering the day.</summary>
	public required string BlockName { get; init; }

	/// <summary>Gets the 1-based week number within the block; week 1 starts on the block's first day.</summary>
	public required int WeekNumber { get; init; }

	/// <summary>Gets the wave role of that week.</summary>
	public required TrainingWeekType WeekType { get; init; }

	/// <summary>Gets the block's re-test date, or <see langword="null"/> when the block has none.</summary>
	public DateOnly? RetestDate { get; init; }

	/// <summary>Gets the days from the resolved day to <see cref="RetestDate"/>: 0 on the day, <see langword="null"/> once it has passed.</summary>
	public int? DaysUntilRetest { get; init; }
}
