using System;

namespace Autonomics.Garmin.Auth;

/// <summary>The result of a login or an MFA verify. <see cref="ToString"/> hides the challenge id.</summary>
/// <param name="Status">Connected, MfaPending, Failed, or NotConfigured when no e-mail is set.</param>
/// <param name="ChallengeId">The id to pass to the MFA verify; set only for MfaPending.</param>
/// <param name="ChallengeExpiresAt">When the challenge is dropped; set only for MfaPending.</param>
/// <param name="Failure">The reason; set only for Failed.</param>
public sealed record GarminLoginOutcome(GarminAuthStatus Status, string? ChallengeId, DateTimeOffset? ChallengeExpiresAt, GarminAuthFailure? Failure)
{
	public override string ToString() => $"GarminLoginOutcome({Status}, challenge hidden, expires {ChallengeExpiresAt:O}, {Failure})";
}
