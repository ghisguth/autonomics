using System;

namespace Autonomics.Storage;

/// <summary>The newest run that ended <c>succeeded</c> or <c>partial</c>: when it started and the last day of its window.</summary>
/// <param name="StartedAt">When the run started.</param>
/// <param name="WindowTo">The last day of the run's daily window.</param>
public sealed record SyncSuccess(DateTimeOffset StartedAt, DateOnly WindowTo);
