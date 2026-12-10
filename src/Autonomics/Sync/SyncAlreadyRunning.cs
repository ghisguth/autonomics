using Autonomics.Models;

namespace Autonomics.Sync;

/// <summary>Another run is in progress; no row was recorded.</summary>
/// <param name="Run">The <c>running</c> row.</param>
public sealed record SyncAlreadyRunning(SyncRunDto Run) : SyncStart;
