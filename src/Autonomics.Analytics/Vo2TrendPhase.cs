using System;

using Autonomics.Models;

namespace Autonomics.Analytics;

/// <summary>One phase of the trend, unrounded.</summary>
/// <param name="Kind">The direction.</param>
/// <param name="Start">The first day.</param>
/// <param name="End">The last day.</param>
/// <param name="StartMean">The rolling mean on the first day.</param>
/// <param name="EndMean">The rolling mean on the last day.</param>
/// <param name="LoadAerobicHighAvg">The mean high aerobic load of the phase's rows that have one.</param>
/// <param name="LoadAerobicLowAvg">The mean low aerobic load of the phase's rows that have one.</param>
/// <param name="StressAvg">The mean average stress of the phase's rows that have one.</param>
/// <param name="HrvLastNightMsAvg">The mean last-night HRV of the phase's rows that have one.</param>
public sealed record Vo2TrendPhase(
	Vo2PhaseKind Kind,
	DateOnly Start,
	DateOnly End,
	decimal StartMean,
	decimal EndMean,
	decimal? LoadAerobicHighAvg,
	decimal? LoadAerobicLowAvg,
	decimal? StressAvg,
	decimal? HrvLastNightMsAvg)
{
	/// <summary>Gets the calendar days from <see cref="Start"/> to <see cref="End"/>.</summary>
	public int Days => End.DayNumber - Start.DayNumber + 1;

	/// <summary>Gets <see cref="EndMean"/> minus <see cref="StartMean"/>.</summary>
	public decimal Change => EndMean - StartMean;
}
