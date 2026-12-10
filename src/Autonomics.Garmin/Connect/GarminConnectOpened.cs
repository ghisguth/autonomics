namespace Autonomics.Garmin.Connect;

/// <summary>A session that knows the display name; the sync runs its calls on it.</summary>
/// <param name="Session">The per-run session.</param>
public sealed record GarminConnectOpened(IGarminConnectSession Session) : GarminConnectOpen;
