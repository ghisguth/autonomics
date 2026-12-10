using System;

namespace Autonomics.Analytics;

/// <summary>One calendar day of the trend, unrounded.</summary>
/// <param name="Date">The day.</param>
/// <param name="Measured">The measured VO2 max, or <see langword="null"/> when the day was interpolated.</param>
/// <param name="RollingMean">The mean of the last 28 calendar days (fewer at the start).</param>
/// <param name="Slope">The rolling mean minus the previous day's; 0 on the first day.</param>
public sealed record Vo2TrendDay(DateOnly Date, decimal? Measured, decimal RollingMean, decimal Slope);
