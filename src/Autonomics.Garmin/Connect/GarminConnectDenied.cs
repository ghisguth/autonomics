namespace Autonomics.Garmin.Connect;

/// <summary>The status forbids contacting Garmin; the sync records a skipped run.</summary>
/// <param name="Status">Any status but Connected.</param>
public sealed record GarminConnectDenied(GarminAuthStatus Status) : GarminConnectOpen;
