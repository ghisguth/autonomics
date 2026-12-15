using System;

using Autonomics.Garmin;
using Autonomics.Garmin.Auth;
using Autonomics.Models;

using Microsoft.AspNetCore.Http;

namespace Autonomics.GarminAuth;

/// <summary>Maps the Garmin session's vocabulary (<c>Autonomics.Garmin</c>) onto the wire's (<c>Autonomics.Models</c>). Every switch is exhaustive: an unknown value throws instead of being guessed.</summary>
internal static class GarminWire
{
	private const string TypePrefix = "urn:autonomics:problem:garmin-";

	/// <summary>Gets the answer when no Garmin e-mail is configured: nothing was sent to Garmin.</summary>
	public static GarminProblem NotConfigured { get; } = new(StatusCodes.Status409Conflict, TypePrefix + "not-configured", "Garmin is not configured: no e-mail is set.");

	/// <summary>Maps the session status.</summary>
	/// <param name="status">The status.</param>
	/// <returns>The wire status.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The status is not a known one.</exception>
	public static GarminConnectionStatus ToWire(GarminAuthStatus status) => status switch
	{
		GarminAuthStatus.NotConfigured => GarminConnectionStatus.NotConfigured,
		GarminAuthStatus.Connected => GarminConnectionStatus.Connected,
		GarminAuthStatus.Expired => GarminConnectionStatus.Expired,
		GarminAuthStatus.MfaPending => GarminConnectionStatus.MfaPending,
		GarminAuthStatus.Failed => GarminConnectionStatus.Failed,
		_ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown Garmin auth status."),
	};

	/// <summary>Maps the reason a login or MFA step failed.</summary>
	/// <param name="failure">The failure.</param>
	/// <returns>The status code, problem type and title the route answers.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The failure is not a known one.</exception>
	public static GarminProblem ProblemFor(GarminAuthFailure failure) => failure switch
	{
		GarminAuthFailure.InvalidCredentials => new GarminProblem(StatusCodes.Status422UnprocessableEntity, TypePrefix + "invalid-credentials", "Garmin rejected the e-mail or password."),
		GarminAuthFailure.MfaRejected => new GarminProblem(StatusCodes.Status422UnprocessableEntity, TypePrefix + "mfa-rejected", "Garmin rejected the MFA code."),
		GarminAuthFailure.MfaExpired => new GarminProblem(StatusCodes.Status410Gone, TypePrefix + "mfa-expired", "The MFA code expired or no login is waiting for one."),
		GarminAuthFailure.RateLimited => new GarminProblem(StatusCodes.Status429TooManyRequests, TypePrefix + "rate-limited", "Garmin is rate limiting logins."),
		GarminAuthFailure.Blocked => new GarminProblem(StatusCodes.Status502BadGateway, TypePrefix + "blocked", "Garmin blocked the login request."),
		GarminAuthFailure.Outage => new GarminProblem(StatusCodes.Status502BadGateway, TypePrefix + "outage", "Garmin is down; try again later."),
		GarminAuthFailure.Rejected => new GarminProblem(StatusCodes.Status502BadGateway, TypePrefix + "rejected", "Garmin refused the DI-OAuth2 token exchange."),
		GarminAuthFailure.AlreadyConnected => new GarminProblem(StatusCodes.Status409Conflict, TypePrefix + "already-connected", "Garmin is already connected."),
		GarminAuthFailure.Unexpected => new GarminProblem(StatusCodes.Status502BadGateway, TypePrefix + "unexpected", "Garmin answered in a way this app does not understand."),
		_ => throw new ArgumentOutOfRangeException(nameof(failure), failure, "Unknown Garmin auth failure."),
	};
}
