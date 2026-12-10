using System;

namespace Autonomics.Models;

/// <summary>The body of a successful login or MFA step.</summary>
public sealed class GarminLoginResponse
{
	/// <summary>Gets the new status: <c>connected</c>, or <c>mfaPending</c> when a code is needed.</summary>
	public required GarminConnectionStatus Status { get; init; }

	/// <summary>Gets the id to send with the MFA code; set only for <c>mfaPending</c>.</summary>
	public string? ChallengeId { get; init; }

	/// <summary>Gets when the challenge is dropped; set only for <c>mfaPending</c>.</summary>
	public DateTimeOffset? ChallengeExpiresAt { get; init; }
}
