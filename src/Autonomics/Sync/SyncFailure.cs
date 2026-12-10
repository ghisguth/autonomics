using Autonomics.Garmin.Auth;

namespace Autonomics.Sync;

/// <summary>One failed call or store of a run.</summary>
/// <param name="Kind">The failure name: a <c>GarminFetchFailure</c>, <c>StoreFailed</c>, <c>BadStartTime</c> or <c>Unparseable</c>.</param>
/// <param name="Step">The printable step: <c>&lt;key&gt; &lt;yyyy-MM-dd&gt;</c>, <c>activities page &lt;start&gt;</c>, <c>download &lt;id&gt;</c>, <c>profile &lt;kind&gt;</c>, <c>activity &lt;id&gt;</c> or <c>open</c>.</param>
/// <param name="Detail">The printable facts of the request, or <see langword="null"/> when none was sent.</param>
/// <param name="ErrorType">The type name of the exception that caused it, or <see langword="null"/>; never its message.</param>
internal sealed record SyncFailure(string Kind, string Step, StepResult? Detail, string? ErrorType);
