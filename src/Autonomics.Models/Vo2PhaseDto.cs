using System;

namespace Autonomics.Models;

/// <summary>A run of days of one VO2 max trend direction, annotated with the means of the training and recovery signals over it.</summary>
public sealed class Vo2PhaseDto
{
	/// <summary>Gets the direction of the phase.</summary>
	public required Vo2PhaseKind Kind { get; init; }

	/// <summary>Gets the first day of the phase.</summary>
	public required DateOnly Start { get; init; }

	/// <summary>Gets the last day of the phase (inclusive).</summary>
	public required DateOnly End { get; init; }

	/// <summary>Gets the number of calendar days from <see cref="Start"/> to <see cref="End"/>.</summary>
	public required int Days { get; init; }

	/// <summary>Gets the rolling mean on <see cref="Start"/>, 2 decimals.</summary>
	public required decimal StartMean { get; init; }

	/// <summary>Gets the rolling mean on <see cref="End"/>, 2 decimals.</summary>
	public required decimal EndMean { get; init; }

	/// <summary>Gets <see cref="EndMean"/> minus <see cref="StartMean"/> before rounding, 2 decimals.</summary>
	public required decimal Change { get; init; }

	/// <summary>Gets the mean high aerobic load over the phase, skipping missing days; <see langword="null"/> without a value.</summary>
	public decimal? LoadAerobicHighAvg { get; init; }

	/// <summary>Gets the mean low aerobic load over the phase, skipping missing days; <see langword="null"/> without a value.</summary>
	public decimal? LoadAerobicLowAvg { get; init; }

	/// <summary>Gets the mean average stress over the phase, skipping missing days; <see langword="null"/> without a value.</summary>
	public decimal? StressAvg { get; init; }

	/// <summary>Gets the mean last-night HRV (ms) over the phase, skipping missing days; <see langword="null"/> without a value.</summary>
	public decimal? HrvLastNightMsAvg { get; init; }
}
