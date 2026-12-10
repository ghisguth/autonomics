using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Garmin;
using Autonomics.Garmin.Auth;
using Autonomics.GarminAuth;
using Autonomics.Models;
using Autonomics.Sync;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Autonomics.Controllers;

/// <summary>
/// The Garmin connection from the SPA's side: its status, the login with the password and the MFA step. The password and
/// the code pass through once: they are handed to the session, never stored, never logged, never echoed, and every failure
/// is a <c>Problem</c> with a fixed title and no detail (docs/architecture/GARMIN.md §2).
/// </summary>
[ApiController]
[Route("api/auth/garmin")]
public sealed partial class GarminAuthController : ControllerBase
{
	private const int MaxPasswordLength = 256;
	private const int MaxIdentifierLength = 64;

	private readonly ILogger<GarminAuthController> _logger;
	private readonly IGarminSession? _session;
	private readonly ISyncService? _sync;

	/// <summary>Initializes a new instance of the <see cref="GarminAuthController"/> class.</summary>
	/// <param name="logger">The logger.</param>
	/// <param name="session">The Garmin session, or <see langword="null"/> when no database is configured.</param>
	/// <param name="sync">The sync service, or <see langword="null"/> when no database is configured.</param>
	public GarminAuthController(ILogger<GarminAuthController> logger, IGarminSession? session = null, ISyncService? sync = null)
	{
		_logger = logger;
		_session = session;
		_sync = sync;
	}

	/// <summary>Returns the stored connection state without contacting Garmin.</summary>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The state, or <c>503</c> without a database.</returns>
	[HttpGet("status")]
	[ProducesResponseType<GarminAuthStatusResponse>(StatusCodes.Status200OK)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> GetStatusAsync(CancellationToken cancellationToken)
	{
		if (_session is null)
		{
			return NoDatabase();
		}

		var state = await _session.GetStateAsync(cancellationToken).ConfigureAwait(false);
		return Ok(new GarminAuthStatusResponse { Status = GarminWire.ToWire(state.Status), UpdatedAt = state.UpdatedAt, LastError = state.LastError });
	}

	/// <summary>Logs in with the configured e-mail and the given password (DI-OAuth2 behind the Garmin SSO).</summary>
	/// <param name="request">The password.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns><c>200</c> connected or waiting for an MFA code, or a problem with a fixed type.</returns>
	[HttpPost("login")]
	[ProducesResponseType<GarminLoginResponse>(StatusCodes.Status200OK)]
	[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
	[ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
	[ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
	[ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
	[ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> LoginAsync([FromBody] GarminLoginRequest request, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(request);
		if (_session is null)
		{
			return NoDatabase();
		}

		var errors = new Dictionary<string, string[]>();
		Require(errors, "password", request.Password, MaxPasswordLength);
		if (errors.Count > 0)
		{
			return ValidationProblem(new ValidationProblemDetails(errors));
		}

		var outcome = await _session.LoginAsync(request.Password, cancellationToken).ConfigureAwait(false);
		return await AnswerAsync("login", outcome).ConfigureAwait(false);
	}

	/// <summary>Answers the MFA challenge once.</summary>
	/// <param name="request">The challenge id and the code.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns><c>200</c> connected, or a problem with a fixed type (<c>410</c> when the challenge is gone).</returns>
	[HttpPost("mfa")]
	[ProducesResponseType<GarminLoginResponse>(StatusCodes.Status200OK)]
	[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
	[ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
	[ProducesResponseType<ProblemDetails>(StatusCodes.Status410Gone)]
	[ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
	[ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
	[ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> VerifyMfaAsync([FromBody] GarminMfaRequest request, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(request);
		if (_session is null)
		{
			return NoDatabase();
		}

		var errors = new Dictionary<string, string[]>();
		Require(errors, "challengeId", request.ChallengeId, MaxIdentifierLength);
		Require(errors, "code", request.Code, MaxIdentifierLength);
		if (errors.Count > 0)
		{
			return ValidationProblem(new ValidationProblemDetails(errors));
		}

		var outcome = await _session.VerifyMfaAsync(request.ChallengeId, request.Code, cancellationToken).ConfigureAwait(false);
		return await AnswerAsync("mfa", outcome).ConfigureAwait(false);
	}

	[LoggerMessage(Level = LogLevel.Information, Message = "Garmin auth {Route}: {Outcome}")]
	private static partial void LogAttempt(ILogger logger, string route, string outcome);

	[LoggerMessage(Level = LogLevel.Warning, Message = "The catch-up sync after a Garmin login did not start: {ExceptionType}")]
	private static partial void LogCatchUpFailed(ILogger logger, string exceptionType);

	private static void Require(Dictionary<string, string[]> errors, string field, string? value, int maxLength)
	{
		if (string.IsNullOrWhiteSpace(value))
		{
			errors[field] = [$"{field} is required."];
		}
		else if (value.Length > maxLength)
		{
			errors[field] = [$"{field} must be at most {maxLength} characters."];
		}
	}

	private ObjectResult NoDatabase() => Problem(title: "No database is configured.", statusCode: StatusCodes.Status503ServiceUnavailable);

	private ObjectResult Fail(GarminProblem problem) => Problem(title: problem.Title, statusCode: problem.StatusCode, type: problem.Type);

	private async Task<IActionResult> AnswerAsync(string route, GarminLoginOutcome outcome)
	{
		switch (outcome.Status)
		{
			case GarminAuthStatus.Connected:
				LogAttempt(_logger, route, nameof(GarminAuthStatus.Connected));
				await StartCatchUpAsync().ConfigureAwait(false);
				return Ok(new GarminLoginResponse { Status = GarminConnectionStatus.Connected });
			case GarminAuthStatus.MfaPending:
				LogAttempt(_logger, route, nameof(GarminAuthStatus.MfaPending));
				return Ok(new GarminLoginResponse { Status = GarminConnectionStatus.MfaPending, ChallengeId = outcome.ChallengeId, ChallengeExpiresAt = outcome.ChallengeExpiresAt });
			case GarminAuthStatus.NotConfigured:
				LogAttempt(_logger, route, nameof(GarminAuthStatus.NotConfigured));
				return Fail(GarminWire.NotConfigured);
			case GarminAuthStatus.Failed when outcome.Failure is { } failure:
				LogAttempt(_logger, route, failure.ToString());
				return Fail(GarminWire.ProblemFor(failure));
			case GarminAuthStatus.Expired:
			case GarminAuthStatus.Failed:
			default:
				throw new InvalidOperationException($"A login produced the status {outcome.Status}, which no route answer is defined for.");
		}
	}

	// The tokens are stored by now, so nothing here may turn the login into an error; CancellationToken.None because a client that disconnects must not cancel the start.
	private async Task StartCatchUpAsync()
	{
		if (_sync is null)
		{
			return;
		}

		try
		{
			await _sync.StartAsync(SyncTrigger.CatchUp, CancellationToken.None).ConfigureAwait(false);
		}
		catch (Exception ex) when (ex is not OperationCanceledException)
		{
			LogCatchUpFailed(_logger, ex.GetType().Name);
		}
	}
}
