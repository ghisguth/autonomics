using System;

namespace Autonomics.Storage;

/// <summary>The newest run that ended <c>succeeded</c> or <c>partial</c>: when it started, the last day of its window and where the next window must resume.</summary>
/// <param name="StartedAt">When the run started.</param>
/// <param name="WindowTo">The last day of the run's daily window.</param>
/// <param name="ResumeFrom">The oldest day of the run's window that the next run must fetch again (docs/architecture/GARMIN.md §4), or <see langword="null"/> when there is none.</param>
public sealed record SyncSuccess(DateTimeOffset StartedAt, DateOnly WindowTo, DateOnly? ResumeFrom = null);
