using System;

namespace Autonomics.Models;

/// <summary>The goal and cut tracker verdict of one date (docs/architecture/ANALYTICS.md §11): the weight against the target band with its rate and ETA, and the fat-free mass against the lean-mass floor.</summary>
public sealed class BodyGoalDto
{
	/// <summary>Gets the date the verdict is as of.</summary>
	public required DateOnly Date { get; init; }

	/// <summary>Gets the date of the last reading the verdict used, or <see langword="null"/> without readings.</summary>
	public DateOnly? LastReadingDate { get; init; }

	/// <summary>Gets the days of readings the weekly rate fits (always 28).</summary>
	public required int WindowDays { get; init; }

	/// <summary>Gets the effective targets the verdict used.</summary>
	public required TargetSettings Targets { get; init; }

	/// <summary>Gets the smoothed weight at the last reading, or <see langword="null"/> without readings.</summary>
	public decimal? WeightTrendKg { get; init; }

	/// <summary>Gets the least-squares weekly rate of the raw readings, or <see langword="null"/> without at least four readings spanning fourteen days.</summary>
	public decimal? WeightRateKgPerWeek { get; init; }

	/// <summary>Gets where the smoothed weight stands against the band.</summary>
	public required WeightBandPosition BandPosition { get; init; }

	/// <summary>Gets the kilograms from the band edge the trend must cross, or <see langword="null"/> when the position is unknown.</summary>
	public decimal? BandDistanceKg { get; init; }

	/// <summary>Gets the day the trend reaches the band when it moves toward it, or <see langword="null"/> otherwise or beyond ten years.</summary>
	public DateOnly? BandEta { get; init; }

	/// <summary>Gets the smoothed fat-free mass at its last reading, or <see langword="null"/> without fat-free readings.</summary>
	public decimal? FatFreeTrendKg { get; init; }

	/// <summary>Gets the least-squares weekly rate of the raw fat-free readings, or <see langword="null"/> without at least four spanning fourteen days.</summary>
	public decimal? FatFreeRateKgPerWeek { get; init; }

	/// <summary>Gets the kilograms between the fat-free trend and the floor, or <see langword="null"/> without either.</summary>
	public decimal? FloorMarginKg { get; init; }

	/// <summary>Gets the fat-free share of the weight loss while weight falls at least the cut rate, or <see langword="null"/> otherwise.</summary>
	public decimal? LeanShare { get; init; }

	/// <summary>Gets what the fat-free mass says about the cut.</summary>
	public required LeanMassStatus LeanStatus { get; init; }
}
