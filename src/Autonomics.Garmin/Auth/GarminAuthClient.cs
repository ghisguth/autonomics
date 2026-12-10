using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Autonomics.Garmin.Auth;

/// <summary>The production Garmin login: mobile SSO, MFA, the DI-OAuth2 service-ticket exchange and the rotating refresh (the flow M2.1 proved). Every login or refresh runs in its own session with its own cookie jar; a login that needs MFA parks its session for <see cref="MfaChallengeLifetime"/>. There are no retries beyond the client ids the exchange already tries.</summary>
public sealed class GarminAuthClient : IGarminAuthClient, IDisposable
{
	/// <summary>How long a parked MFA session lives; a challenge is expired when <c>now &gt;= createdAt + lifetime</c>.</summary>
	public static readonly TimeSpan MfaChallengeLifetime = TimeSpan.FromMinutes(5);

	private const string RefreshStep = "di-refresh";
	private const string VerifyStep = "mfa-verify";

	private readonly GarminEndpoints _endpoints;
	private readonly Func<HttpMessageHandler> _createHandler;
	private readonly TimeProvider _time;
	private readonly MfaChallengeStore _challenges;

	public GarminAuthClient(GarminBaseUrls baseUrls, Func<HttpMessageHandler> createHandler, TimeProvider time)
	{
		ArgumentNullException.ThrowIfNull(baseUrls);
		ArgumentNullException.ThrowIfNull(createHandler);
		ArgumentNullException.ThrowIfNull(time);
		_endpoints = new GarminEndpoints(baseUrls);
		_createHandler = createHandler;
		_time = time;
		_challenges = new MfaChallengeStore(time, MfaChallengeLifetime);
	}

	public async Task<GarminLoginResult> LoginAsync(string email, string password, CancellationToken cancellationToken)
	{
		ArgumentException.ThrowIfNullOrEmpty(email);
		ArgumentException.ThrowIfNullOrEmpty(password);
#pragma warning disable CA2000 // Reason: the finally disposes the session unless the challenge store took ownership of it.
		var session = NewSession();
#pragma warning restore CA2000
		var parked = false;
		try
		{
			var reply = await session.Sso.LoginAsync(email, password, cancellationToken).ConfigureAwait(false);
			if (reply.Step.Outcome == StepOutcome.MfaRequired)
			{
				var (challengeId, expiresAt) = _challenges.Park(session, reply.MfaMethod ?? "email");
				parked = true;
				return new GarminLoginResult.MfaRequired(challengeId, expiresAt);
			}

			if (reply.Step.Outcome != StepOutcome.Success || reply.Ticket is null)
			{
				return new GarminLoginResult.Failed(MapLogin(reply.Step), reply.Step);
			}

			return await ExchangeAsync(session, reply.Ticket, cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			if (!parked)
			{
				session.Dispose();
			}
		}
	}

	public async Task<GarminLoginResult> VerifyMfaAsync(string challengeId, string code, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(challengeId);
		ArgumentException.ThrowIfNullOrEmpty(code);
		if (_challenges.Take(challengeId) is not var (session, method))
		{
			return new GarminLoginResult.Failed(GarminAuthFailure.MfaExpired, NoRequest(VerifyStep, StepOutcome.Rejected));
		}

		using (session)
		{
			var reply = await session.Sso.VerifyMfaAsync(method, code, cancellationToken).ConfigureAwait(false);
			if (reply.Step.Outcome != StepOutcome.Success || reply.Ticket is null)
			{
				return new GarminLoginResult.Failed(MapVerify(reply.Step), reply.Step);
			}

			return await ExchangeAsync(session, reply.Ticket, cancellationToken).ConfigureAwait(false);
		}
	}

	public async Task<GarminRefreshResult> RefreshAsync(GarminTokenSet tokens, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(tokens);
		if (string.IsNullOrEmpty(tokens.RefreshToken))
		{
			return new GarminRefreshResult.Rejected(NoRequest(RefreshStep, StepOutcome.Rejected));
		}

		using var session = NewSession();
		var reply = await session.Di.RefreshAsync(tokens, cancellationToken).ConfigureAwait(false);
		if (reply.Step.Outcome == StepOutcome.Success && reply.Tokens is not null)
		{
			return new GarminRefreshResult.Refreshed(reply.Tokens);
		}

		return IsRefusal(reply.Step)
			? new GarminRefreshResult.Rejected(reply.Step)
			: new GarminRefreshResult.Transient(MapShared(reply.Step.Outcome), reply.Step);
	}

	public void Dispose() => _challenges.Dispose();

	/// <summary>A refusal is a Rejected step that Garmin answered with a 4xx; a 200 without tokens, or a last attempt lost in transport, is not one.</summary>
	private static bool IsRefusal(StepResult step) => step is { Outcome: StepOutcome.Rejected, Status: >= 400 and < 500 };

	private static StepResult NoRequest(string step, StepOutcome outcome) => new(step, outcome, 0, BodyKind.Other, null, null, null, 0, null);

	private static GarminAuthFailure MapShared(StepOutcome outcome) => outcome switch
	{
		StepOutcome.RateLimited => GarminAuthFailure.RateLimited,
		StepOutcome.Blocked => GarminAuthFailure.Blocked,
		StepOutcome.Success or StepOutcome.MfaRequired or StepOutcome.InvalidCredentials or StepOutcome.Rejected or StepOutcome.Unexpected => GarminAuthFailure.Unexpected,
		_ => GarminAuthFailure.Unexpected,
	};

	private static GarminAuthFailure MapLogin(StepResult step) => step.Outcome == StepOutcome.InvalidCredentials ? GarminAuthFailure.InvalidCredentials : MapShared(step.Outcome);

	private static GarminAuthFailure MapVerify(StepResult step)
	{
		if (step.Outcome is StepOutcome.RateLimited or StepOutcome.Blocked)
		{
			return MapShared(step.Outcome);
		}

		// Any other JSON verdict that is not SUCCESSFUL is a wrong code; a non-JSON reply or a transport error is not.
		return step is { Body: BodyKind.Json, Status: > 0 } && step.Result != "SUCCESSFUL" ? GarminAuthFailure.MfaRejected : GarminAuthFailure.Unexpected;
	}

	private static async Task<GarminLoginResult> ExchangeAsync(AuthSession session, string ticket, CancellationToken cancellationToken)
	{
		var reply = await session.Di.ExchangeAsync(ticket, cancellationToken).ConfigureAwait(false);
		if (reply.Step.Outcome != StepOutcome.Success || reply.Tokens is null)
		{
			var failure = IsRefusal(reply.Step) ? GarminAuthFailure.Rejected : MapShared(reply.Step.Outcome);
			return new GarminLoginResult.Failed(failure, reply.Step);
		}

		// A session that cannot refresh would force a new login within a day.
		return string.IsNullOrEmpty(reply.Tokens.RefreshToken)
			? new GarminLoginResult.Failed(GarminAuthFailure.Unexpected, reply.Step)
			: new GarminLoginResult.Connected(reply.Tokens);
	}

	private AuthSession NewSession() => new(_createHandler(), _endpoints, _time);
}
