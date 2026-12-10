using System;

namespace Autonomics.Garmin.Auth;

/// <summary>The outcome of a login or an MFA verify. No <c>ToString</c> shows a token, a ticket or a challenge id, so a result can be logged.</summary>
public abstract record GarminLoginResult
{
	private GarminLoginResult()
	{
	}

	/// <summary>Logged in; store the set.</summary>
	/// <param name="Tokens">The tokens of the new session.</param>
	public sealed record Connected(GarminTokenSet Tokens) : GarminLoginResult
	{
		public sealed override string ToString() => "Connected(tokens hidden)";
	}

	/// <summary>Garmin wants an MFA code; the session is parked under the challenge id.</summary>
	/// <param name="ChallengeId">The random single-use id to pass to <see cref="IGarminAuthClient.VerifyMfaAsync"/>.</param>
	/// <param name="ExpiresAt">When the parked session is dropped.</param>
	public sealed record MfaRequired(string ChallengeId, DateTimeOffset ExpiresAt) : GarminLoginResult
	{
		public sealed override string ToString() => $"MfaRequired(expires {ExpiresAt:O}, challenge hidden)";
	}

	/// <summary>The login did not succeed.</summary>
	/// <param name="Failure">The reason.</param>
	/// <param name="Diagnostics">The safe record of the step that failed (no body, token or ticket).</param>
	public sealed record Failed(GarminAuthFailure Failure, StepResult Diagnostics) : GarminLoginResult;
}
