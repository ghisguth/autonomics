using System;
using System.Collections.Generic;

namespace Autonomics.Models;

/// <summary>The projected daily wellness series of a range and the VO2 max trend (<c>GET /api/wellness</c>).</summary>
public sealed class WellnessResponse
{
	/// <summary>Gets the first day of the range.</summary>
	public required DateOnly From { get; init; }

	/// <summary>Gets the last day of the range (inclusive).</summary>
	public required DateOnly To { get; init; }

	/// <summary>Gets the selected metric keys (all of them when <c>metrics</c> was absent), sorted ordinally.</summary>
	public required IReadOnlyList<string> Metrics { get; init; }

	/// <summary>Gets one entry per stored day of the range, oldest first; a day without a row is absent and an unselected metric is <see langword="null"/>.</summary>
	public required IReadOnlyList<DailyWellnessDto> Days { get; init; }

	/// <summary>Gets the VO2 max trend; <see langword="null"/> unless <c>vo2Max</c> is selected and the history holds a reading.</summary>
	public Vo2TrendDto? Vo2Trend { get; init; }
}
