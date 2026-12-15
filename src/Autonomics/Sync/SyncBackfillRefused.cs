namespace Autonomics.Sync;

/// <summary>The backfill did not start and nothing was recorded: <c>from</c> is too old, or nothing older is left.</summary>
/// <param name="Reason">The sentence the route returns as the problem title.</param>
public sealed record SyncBackfillRefused(string Reason) : SyncStart;
