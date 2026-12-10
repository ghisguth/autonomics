using System;

namespace Autonomics.Storage;

/// <summary>The newest run that ended <c>succeeded</c> or <c>partial</c>: when it started, the last day of its window and where the next window must resume.</summary>
/// <param name="StartedAt">When the run started.</param>
/// <param name="WindowTo">The last day of the run's daily window.</param>
/// <param name="ResumeFrom">The oldest day of the run's window that had no successful daily call, or <see langword="null"/> when every day had one.</param>
public sealed record SyncSuccess(DateTimeOffset StartedAt, DateOnly WindowTo, DateOnly? ResumeFrom = null);
