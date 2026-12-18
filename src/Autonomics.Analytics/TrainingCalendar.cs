using System;
using System.Collections.Generic;

using Autonomics.Models;

namespace Autonomics.Analytics;

/// <summary>
/// The training block calendar resolver (docs/architecture/ANALYTICS.md §8): a day resolves against the configured
/// blocks (Decision D1, Option A) into the block's 1-based week number, the wave role of that week, and the re-test
/// countdown. Week 1 starts on the block's first day and the wave repeats from there; without a wave the default
/// 8-week wave applies. A day no block covers resolves to <see langword="null"/>.
/// </summary>
public static class TrainingCalendar
{
	/// <summary>The default wave a block without one repeats from its first day: three build, one deload, three push, one test.</summary>
	public static readonly IReadOnlyList<TrainingWeekType> DefaultWave = [TrainingWeekType.Build, TrainingWeekType.Build, TrainingWeekType.Build, TrainingWeekType.Deload, TrainingWeekType.Push, TrainingWeekType.Push, TrainingWeekType.Push, TrainingWeekType.Test];

	/// <summary>Resolves one day against the calendar.</summary>
	/// <param name="settings">The configured calendar, or <see langword="null"/> or without blocks for no context.</param>
	/// <param name="date">The day to resolve.</param>
	/// <returns>The block's week the day sits in with its re-test countdown, or <see langword="null"/> when no block covers the day.</returns>
	public static TrainingCalendarDayDto? Resolve(TrainingCalendarSettings? settings, DateOnly date)
	{
		if (settings is null)
		{
			return null;
		}

		foreach (var block in settings.Blocks)
		{
			if (date < block.StartDate || date > block.EndDate)
			{
				continue;
			}

			var weekNumber = ((date.DayNumber - block.StartDate.DayNumber) / 7) + 1;
			var wave = block.WaveWeeks ?? DefaultWave;
			int? daysUntilRetest = block.RetestDate is { } retest ? retest.DayNumber - date.DayNumber : null;
			return new TrainingCalendarDayDto
			{
				BlockName = block.Name,
				WeekNumber = weekNumber,
				WeekType = wave[(weekNumber - 1) % wave.Count],
				RetestDate = block.RetestDate,
				DaysUntilRetest = daysUntilRetest is < 0 ? null : daysUntilRetest,
			};
		}

		return null;
	}
}
