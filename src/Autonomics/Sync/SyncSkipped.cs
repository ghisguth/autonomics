using Autonomics.Models;

namespace Autonomics.Sync;

/// <summary>The run did not start: authentication is not connected, or the cool-down after a rate limit holds.</summary>
/// <param name="Run">The <c>skipped</c> row that was recorded.</param>
public sealed record SyncSkipped(SyncRunDto Run) : SyncStart;
