namespace Autonomics.Garmin.Auth;

/// <summary>The status forbids contacting Garmin; the sync records a skipped run.</summary>
/// <param name="Status">Any status but Connected.</param>
public sealed record GarminAccessDenied(GarminAuthStatus Status) : GarminAccess;
