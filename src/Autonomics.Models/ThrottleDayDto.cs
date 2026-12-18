using System;

namespace Autonomics.Models;

/// <summary>The Readiness Throttle for one calendar day: the condition, its directive, the three voting signals, the short-sleep and the HRV-falling signals.</summary>
public sealed class ThrottleDayDto
{
	/// <summary>Gets the local day.</summary>
	public required DateOnly Date { get; init; }

	/// <summary>Gets the condition.</summary>
	public required ThrottleCondition Condition { get; init; }

	/// <summary>Gets the training directive; <see langword="null"/> when the condition is unknown.</summary>
	public string? Directive { get; init; }

	/// <summary>Gets the HRV signal.</summary>
	public required ThrottleSignalDto Hrv { get; init; }

	/// <summary>Gets the sleep signal.</summary>
	public required ThrottleSignalDto Sleep { get; init; }

	/// <summary>Gets the readiness signal.</summary>
	public required ThrottleSignalDto Readiness { get; init; }

	/// <summary>Gets the non-voting short-sleep signal.</summary>
	public required ThrottleShortSleepDto ShortSleep { get; init; }

	/// <summary>Gets the non-voting HRV-falling signal.</summary>
	public required ThrottleHrvFallingDto HrvFalling { get; init; }

	/// <summary>Gets the latest date on or before <see cref="Date"/> that has an overnight value; <see langword="null"/> when the fetched range has none.</summary>
	public DateOnly? LatestOvernightDate { get; init; }

	/// <summary>Gets where <see cref="Date"/> sits in the training block calendar, or <see langword="null"/> when no block covers it; a <c>deload</c> week softens the directive's strength guidance.</summary>
	public TrainingCalendarDayDto? TrainingCalendar { get; init; }
}
