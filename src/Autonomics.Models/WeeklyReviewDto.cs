using System;
using System.Collections.Generic;

namespace Autonomics.Models;

/// <summary>The weekly review of a range (<c>GET /api/weekly</c>): the latest full non-empty week W against the prior full week and the baseline mean.</summary>
public sealed class WeeklyReviewDto
{
	/// <summary>Gets the Monday of the digest week W, the last full non-empty week of the range.</summary>
	public required DateOnly WeekStart { get; init; }

	/// <summary>Gets the number of baseline weeks: the up to 4 full non-empty weeks right before W, W never in it.</summary>
	public required int BaselineWeeks { get; init; }

	/// <summary>Gets the six review rows, in metric order.</summary>
	public required IReadOnlyList<WeeklyReviewMetricDto> Metrics { get; init; }
}
