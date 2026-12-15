using System;

namespace Autonomics.Storage.Entities;

/// <summary>A row of <c>sync_runs</c> (db/migrations, docs/architecture/DATA-MODEL.md §5).</summary>
public sealed class SyncRunEntity
{
	/// <summary>Gets or sets the run id (<c>bigserial</c>).</summary>
	public long Id { get; set; }

	/// <summary>Gets or sets what started the run, as its wire value (<c>schedule</c>, <c>manual</c>, <c>catch_up</c>).</summary>
	public required string Trigger { get; set; }

	/// <summary>Gets or sets the outcome, as its wire value (<c>running</c>, <c>succeeded</c>, <c>partial</c>, <c>failed</c>, <c>skipped</c>, <c>stub</c>).</summary>
	public required string Status { get; set; }

	/// <summary>Gets or sets when the run started.</summary>
	public DateTimeOffset StartedAt { get; set; }

	/// <summary>Gets or sets when the run finished.</summary>
	public DateTimeOffset? FinishedAt { get; set; }

	/// <summary>Gets or sets the Garmin authentication status when the run started.</summary>
	public string? AuthStatus { get; set; }

	/// <summary>Gets or sets the first day of the daily re-fetch window.</summary>
	public DateOnly? WindowFrom { get; set; }

	/// <summary>Gets or sets the last day of the daily re-fetch window.</summary>
	public DateOnly? WindowTo { get; set; }

	/// <summary>Gets or sets the number of daily payloads inserted or replaced.</summary>
	public int DailyUpserts { get; set; }

	/// <summary>Gets or sets the number of new activities stored.</summary>
	public int ActivitiesAdded { get; set; }

	/// <summary>Gets or sets the number of failed calls and stores of the run.</summary>
	public int Failures { get; set; }

	/// <summary>Gets or sets the per-endpoint counts as JSON text (numbers only, never a body; DATA-MODEL.md §5).</summary>
	public string Counts { get; set; } = "{}";

	/// <summary>Gets or sets the failed steps as a JSON array (names, days, kinds, HTTP status codes; DATA-MODEL.md §5).</summary>
	public string FailedSteps { get; set; } = "[]";

	/// <summary>Gets or sets the error that stopped the run.</summary>
	public string? Error { get; set; }

	/// <summary>Gets or sets the oldest day of the window that had no successful daily call (set on a <c>succeeded</c> or <c>partial</c> run; <see langword="null"/> when every day had one), where the next full window starts.</summary>
	public DateOnly? ResumeFrom { get; set; }

	/// <summary>Gets or sets which Garmin the run read: <c>sync</c> (the real one) or <c>mock</c> (MockGarmin, Development only).</summary>
	public string Source { get; set; } = "sync";
}
