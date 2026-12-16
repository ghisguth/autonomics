using System;
using System.Collections.Generic;

namespace Autonomics.Models;

/// <summary>The Monday-Sunday rollups of a range (<c>GET /api/weekly</c>), oldest week first.</summary>
public sealed class WeeklyResponse
{
	/// <summary>Gets the first day of the range.</summary>
	public required DateOnly From { get; init; }

	/// <summary>Gets the last day of the range (inclusive).</summary>
	public required DateOnly To { get; init; }

	/// <summary>Gets one entry per Monday from the Monday of <see cref="From"/> to the Monday of <see cref="To"/>.</summary>
	public required IReadOnlyList<WeeklyRollupDto> Weeks { get; init; }

	/// <summary>Gets the Monday of the digest week, the last full week of the range; null without one.</summary>
	public DateOnly? DigestWeekStart { get; init; }

	/// <summary>Gets the observations of the digest week, in topic order; empty when no signal clears its threshold.</summary>
	public required IReadOnlyList<DigestObservationDto> Digest { get; init; }

	/// <summary>Gets the weekly review — the digest week against the prior full week and the baseline mean; null when the range holds fewer than two full non-empty weeks.</summary>
	public WeeklyReviewDto? Review { get; init; }
}
