using System;
using System.Collections.Generic;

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

	/// <summary>Gets the first day of the daily re-fetch window, or <see langword="null"/> for a run that has none.</summary>
	public DateOnly? WindowFrom { get; init; }

	/// <summary>Gets the last day of the daily re-fetch window, or <see langword="null"/> for a run that has none.</summary>
	public DateOnly? WindowTo { get; init; }

	/// <summary>Gets the day the next full window starts from (the oldest day the run left to fetch again, docs/architecture/GARMIN.md §4), or <see langword="null"/>.</summary>
	public DateOnly? ResumeFrom { get; init; }

	/// <summary>Gets the number of failed calls and stores of the run; <see cref="FailedSteps"/> lists the first 200.</summary>
	public int Failures { get; init; }

	/// <summary>Gets the endpoints with at least one failed call, by section then name.</summary>
	public IReadOnlyList<SyncFailedEndpointDto> FailedEndpoints { get; init; } = [];

	/// <summary>Gets the run's failed steps in the order they happened, at most the first 200; empty for a run recorded before they were stored.</summary>
	public IReadOnlyList<SyncFailedStepDto> FailedSteps { get; init; } = [];

	/// <summary>Gets when Garmin calls resume after this run, or <see langword="null"/> when the run started no cool-down.</summary>
	public DateTimeOffset? CoolDownUntil { get; init; }
}
