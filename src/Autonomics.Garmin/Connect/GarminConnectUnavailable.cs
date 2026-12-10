using Autonomics.Garmin.Auth;

namespace Autonomics.Garmin.Connect;

/// <summary>The session is intact but this tick has no token; the sync records a failed run.</summary>
/// <param name="Reason">The reason from <see cref="GarminAccess.Unavailable"/>.</param>
public sealed record GarminConnectUnavailable(string Reason) : GarminConnectOpen;
