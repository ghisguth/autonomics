namespace Autonomics.Garmin.Auth;

/// <summary>The session is intact but this tick cannot have a token; the sync records a failed run and the next tick retries.</summary>
/// <param name="Reason">A <see cref="GarminAuthFailure"/> name, or <c>TokenSaveFailed</c>.</param>
public sealed record GarminAccessUnavailable(string Reason) : GarminAccess;
