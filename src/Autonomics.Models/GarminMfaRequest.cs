namespace Autonomics.Models;

/// <summary>The body of <c>POST /api/auth/garmin/mfa</c>. A class, never a record: a record's generated <c>ToString</c> would print the code.</summary>
public sealed class GarminMfaRequest
{
	/// <summary>Gets the challenge id the login answered with.</summary>
	public required string ChallengeId { get; init; }

	/// <summary>Gets the MFA code the user typed; it is used once and never stored, logged or echoed.</summary>
	public required string Code { get; init; }

	/// <inheritdoc />
	public override string ToString() => nameof(GarminMfaRequest);
}
