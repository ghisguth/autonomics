using System;

namespace Autonomics.Models;

/// <summary>The body of <c>POST /api/sync/garmin/backfill</c>.</summary>
public sealed class SyncBackfillRequest
{
	/// <summary>Gets the oldest day the backfill may fetch, at most five years before today.</summary>
	public required DateOnly From { get; init; }
}
