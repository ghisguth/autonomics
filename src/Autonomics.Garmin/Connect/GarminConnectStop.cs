using Autonomics.Garmin.Auth;

namespace Autonomics.Garmin.Connect;

/// <summary>Why a session stopped: every later call returns the same failure without a request.</summary>
/// <param name="Failure">RateLimited, Blocked or Unauthorized.</param>
/// <param name="Refresh">The answer of a failed forced refresh (Denied or Unavailable), null otherwise.</param>
public sealed record GarminConnectStop(GarminFetchFailure Failure, GarminAccess? Refresh);
