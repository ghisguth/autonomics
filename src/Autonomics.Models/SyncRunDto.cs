using System;

namespace Autonomics.Models;

/// <summary>One row of the sync history, as <c>GET /api/sync/runs</c> returns it.</summary>
public sealed class SyncRunDto
{
	/// <summary>Gets the run id.</summary>
	public required long Id { get; init; }

	/// <summary>Gets what started the run.</summary>
	public required SyncTrigger Trigger { get; init; }

	/// <summary>Gets the outcome of the run.</summary>
	public required SyncRunStatus Status { get; init; }

	/// <summary>Gets when the run started.</summary>
	public required DateTimeOffset StartedAt { get; init; }

	/// <summary>Gets when the run finished, or <see langword="null"/> while it runs.</summary>
	public DateTimeOffset? FinishedAt { get; init; }

	/// <summary>Gets the number of daily payloads inserted or replaced.</summary>
	public int DailyUpserts { get; init; }

	/// <summary>Gets the number of new activities stored.</summary>
	public int ActivitiesAdded { get; init; }

	/// <summary>Gets the error that stopped the run, never containing tokens or the password.</summary>
	public string? Error { get; init; }
}
