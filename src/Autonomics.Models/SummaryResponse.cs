using System;

namespace Autonomics.Models;

/// <summary>The executive key numbers of a range (<c>GET /api/summary</c>); averages skip missing days, counts and sums are over what exists.</summary>
public sealed class SummaryResponse
{
	/// <summary>Gets the first day of the range.</summary>
	public required DateOnly From { get; init; }

	/// <summary>Gets the last day of the range (inclusive).</summary>
	public required DateOnly To { get; init; }

	/// <summary>Gets the calendar days of the range.</summary>
	public required int Days { get; init; }

	/// <summary>Gets the days of the range that have a <c>daily_wellness</c> row.</summary>
	public required int DaysWithData { get; init; }

	/// <summary>Gets the VO2 max start and latest value.</summary>
	public required Vo2RangeDto Vo2Max { get; init; }

	/// <summary>Gets the mean last-night HRV in ms (1 decimal), or <see langword="null"/> without a value.</summary>
	public decimal? HrvLastNightMsAvg { get; init; }

	/// <summary>Gets the mean resting heart rate in bpm (1 decimal), or <see langword="null"/> without a value.</summary>
	public decimal? RestingHrBpmAvg { get; init; }

	/// <summary>Gets the mean sleep score (1 decimal), or <see langword="null"/> without a value.</summary>
	public decimal? SleepScoreAvg { get; init; }

	/// <summary>Gets the mean readiness score (1 decimal), or <see langword="null"/> without a value.</summary>
	public decimal? ReadinessScoreAvg { get; init; }

	/// <summary>Gets the mean stress (1 decimal), or <see langword="null"/> without a value.</summary>
	public decimal? StressAvg { get; init; }

	/// <summary>Gets the number of runs.</summary>
	public required int RunSessions { get; init; }

	/// <summary>Gets the run distance in kilometres (2 decimals).</summary>
	public required decimal RunDistanceKm { get; init; }

	/// <summary>Gets the run time in whole seconds (moving time, else elapsed time).</summary>
	public required decimal RunTimeS { get; init; }

	/// <summary>Gets the number of strength sessions.</summary>
	public required int StrengthSessions { get; init; }

	/// <summary>Gets the number of swims.</summary>
	public required int SwimSessions { get; init; }

	/// <summary>Gets the training load over all activities of the range (1 decimal).</summary>
	public required decimal TotalLoad { get; init; }

	/// <summary>Gets where <see cref="To"/> sits in the training block calendar, or <see langword="null"/> when no block covers it.</summary>
	public TrainingCalendarDayDto? TrainingCalendar { get; init; }
}
