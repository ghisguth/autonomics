using System;

namespace Autonomics.Analytics;

/// <summary>One <c>daily_wellness</c> row as the VO2 max trend reads it; <see langword="null"/> is a missing value.</summary>
public sealed class Vo2Reading
{
	/// <summary>Gets the local day.</summary>
	public required DateOnly Date { get; init; }

	/// <summary>Gets the measured VO2 max.</summary>
	public decimal? Vo2Max { get; init; }

	/// <summary>Gets the monthly high aerobic load.</summary>
	public decimal? LoadAerobicHigh { get; init; }

	/// <summary>Gets the monthly low aerobic load.</summary>
	public decimal? LoadAerobicLow { get; init; }

	/// <summary>Gets the average stress.</summary>
	public decimal? StressAvg { get; init; }

	/// <summary>Gets the last-night HRV in ms.</summary>
	public decimal? HrvLastNightMs { get; init; }
}
