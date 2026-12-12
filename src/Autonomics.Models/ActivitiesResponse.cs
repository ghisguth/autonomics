using System;
using System.Collections.Generic;

namespace Autonomics.Models;

/// <summary>Every projected activity of a range (<c>GET /api/activities</c>): runs, strength sessions, swims and the rest, one entry each.</summary>
public sealed class ActivitiesResponse
{
	/// <summary>Gets the first day of the range.</summary>
	public required DateOnly From { get; init; }

	/// <summary>Gets the last day of the range (inclusive).</summary>
	public required DateOnly To { get; init; }

	/// <summary>Gets the activities of the range, oldest first by local start time, then activity id.</summary>
	public required IReadOnlyList<ActivityDto> Activities { get; init; }
}
