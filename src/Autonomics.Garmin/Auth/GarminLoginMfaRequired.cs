using System;

namespace Autonomics.Garmin.Auth;

/// <summary>Garmin wants an MFA code; the session is parked under the challenge id.</summary>
/// <param name="ChallengeId">The random single-use id to pass to <see cref="IGarminAuthClient.VerifyMfaAsync"/>.</param>
/// <param name="ExpiresAt">When the parked session is dropped.</param>
public sealed record GarminLoginMfaRequired(string ChallengeId, DateTimeOffset ExpiresAt) : GarminLoginResult
{
	public sealed override string ToString() => $"GarminLoginMfaRequired(expires {ExpiresAt:O}, challenge hidden)";
}
