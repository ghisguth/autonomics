using System;

namespace Autonomics.Garmin.Auth;

/// <summary>The stored session, without any token.</summary>
/// <param name="Status">The status.</param>
/// <param name="UpdatedAt">When the status last changed; null before the first transition.</param>
/// <param name="LastError">The failure name that ended the last session, or null.</param>
public sealed record GarminSessionState(GarminAuthStatus Status, DateTimeOffset? UpdatedAt, string? LastError);
