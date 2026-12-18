using System;
using System.Collections.Generic;

namespace Autonomics.Models;

/// <summary>
/// One configured training block (Decision D1, Option A): its own dates, an optional re-test date inside them and an
/// optional wave of week types that repeats from <see cref="StartDate"/>; without a wave the default 8-week wave
/// (three build, one deload, three push, one test) applies.
/// </summary>
public sealed class TrainingBlockSetting
{
	/// <summary>Gets the block name shown on the Summary card.</summary>
	public required string Name { get; init; }

	/// <summary>Gets the first day of the block; week 1 starts here.</summary>
	public required DateOnly StartDate { get; init; }

	/// <summary>Gets the last day of the block, inclusive.</summary>
	public required DateOnly EndDate { get; init; }

	/// <summary>Gets the re-test date inside the block, or <see langword="null"/> when the block has none.</summary>
	public DateOnly? RetestDate { get; init; }

	/// <summary>Gets the repeating wave of week types, or <see langword="null"/> for the default 8-week wave.</summary>
	public IReadOnlyList<TrainingWeekType>? WaveWeeks { get; init; }
}
