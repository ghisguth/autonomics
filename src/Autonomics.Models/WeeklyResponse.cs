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
}
