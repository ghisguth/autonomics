using System;

namespace Autonomics.Models;

/// <summary>One calendar day of the VO2 max trend.</summary>
public sealed class Vo2TrendDayDto
{
	/// <summary>Gets the local calendar day.</summary>
	public required DateOnly Date { get; init; }

	/// <summary>Gets the measured VO2 max, or <see langword="null"/> when the day was interpolated.</summary>
	public decimal? Vo2Max { get; init; }

	/// <summary>Gets the 28-calendar-day rolling mean (fewer days at the start of the history), 2 decimals.</summary>
	public required decimal RollingMean { get; init; }

	/// <summary>Gets the rolling mean minus the previous day's (0 on the first day), 4 decimals.</summary>
	public required decimal Slope { get; init; }
}
