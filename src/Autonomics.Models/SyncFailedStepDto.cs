using System;

namespace Autonomics.Models;

/// <summary>One failed step of a sync run, from <c>sync_runs.failed_steps</c> (docs/architecture/DATA-MODEL.md §5).</summary>
public sealed class SyncFailedStepDto
{
	/// <summary>Gets the daily key of a daily step (<c>hrv</c>), else the whole step (<c>activities page 0</c>, <c>download &lt;id&gt;</c>, <c>activity &lt;id&gt;</c>, <c>profile gear</c>, <c>open</c>, <c>refresh</c>).</summary>
	public required string Endpoint { get; init; }

	/// <summary>Gets the day of a daily step, or <see langword="null"/>.</summary>
	public DateOnly? Day { get; init; }

	/// <summary>Gets the failure name: a <c>GarminFetchFailure</c>, <c>StoreFailed</c>, <c>BadStartTime</c> or <c>Unparseable</c>.</summary>
	public required string Kind { get; init; }

	/// <summary>Gets the HTTP status Garmin answered, or <see langword="null"/> when none came (transport error, timeout, no request sent).</summary>
	public int? Status { get; init; }
}
