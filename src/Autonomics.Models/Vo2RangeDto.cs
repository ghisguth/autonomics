using System;

namespace Autonomics.Models;

/// <summary>The VO2 max readings of a range: the first and the latest non-missing value.</summary>
public sealed class Vo2RangeDto
{
	/// <summary>Gets the first reading of the range, or <see langword="null"/> when the range has none.</summary>
	public decimal? First { get; init; }

	/// <summary>Gets the day of <see cref="First"/>.</summary>
	public DateOnly? FirstDate { get; init; }

	/// <summary>Gets the latest reading of the range, or <see langword="null"/> when the range has none.</summary>
	public decimal? Latest { get; init; }

	/// <summary>Gets the day of <see cref="Latest"/>.</summary>
	public DateOnly? LatestDate { get; init; }

	/// <summary>Gets <see cref="Latest"/> minus <see cref="First"/>, or <see langword="null"/> without a reading.</summary>
	public decimal? Change { get; init; }
}
