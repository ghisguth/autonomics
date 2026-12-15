using Autonomics.Models;

namespace Autonomics.Sync;

/// <summary>Another run is in progress; no row was recorded.</summary>
/// <param name="Run">The <c>running</c> row, or for a backfill job in its pause the newest finished run.</param>
public sealed record SyncAlreadyRunning(SyncRunDto Run) : SyncStart;
