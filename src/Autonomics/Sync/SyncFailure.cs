using System;
using System.Globalization;

using Autonomics.Garmin.Auth;

namespace Autonomics.Sync;

/// <summary>One failed call or store of a run; <c>sync_runs.failed_steps</c> stores it (docs/architecture/DATA-MODEL.md §5).</summary>
/// <param name="Kind">The failure name: a <c>GarminFetchFailure</c>, <c>StoreFailed</c>, <c>BadStartTime</c> or <c>Unparseable</c>.</param>
/// <param name="Endpoint">The daily key of a daily step; for any other step the whole step: <c>activities page &lt;start&gt;</c>, <c>download &lt;id&gt;</c>, <c>profile &lt;kind&gt;</c>, <c>activity &lt;id&gt;</c>, <c>open</c> or <c>refresh</c>.</param>
/// <param name="Day">The day of a daily step, else <see langword="null"/>.</param>
/// <param name="Detail">The printable facts of the request, or <see langword="null"/> when none was sent.</param>
/// <param name="ErrorType">The type name of the exception that caused it, or <see langword="null"/>; never its message.</param>
internal sealed record SyncFailure(string Kind, string Endpoint, DateOnly? Day, StepResult? Detail, string? ErrorType)
{
	/// <summary>Gets the printable step: <c>&lt;key&gt; &lt;yyyy-MM-dd&gt;</c> for a daily step, else <see cref="Endpoint"/>.</summary>
	public string Step => Day is { } day ? $"{Endpoint} {day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}" : Endpoint;
}
