using System.Security.Cryptography;

namespace Autonomics.MockGarmin;

/// <summary>The login protocol's state: the account settings, MFA challenges, service tickets and refresh tokens. One lock guards all of it.</summary>
public sealed class AuthState
{
	public const int ChallengeSeconds = 300;

	private const int MfaTokenDays = 30;

	private readonly TimeProvider _time;
	private readonly MockState _tokens;
	private readonly Lock _gate = new();
	private readonly Dictionary<string, Challenge> _challenges = [with(StringComparer.Ordinal)];
	private readonly Dictionary<string, Ticket> _tickets = [with(StringComparer.Ordinal)];
	private readonly Dictionary<string, RefreshToken> _refreshTokens = [with(StringComparer.Ordinal)];
	private readonly List<string> _accessTokens = [];
	private AuthSettings _settings;

	public AuthState(TimeProvider time, MockState tokens, IConfiguration configuration)
	{
		ArgumentNullException.ThrowIfNull(configuration);
		_time = time;
		_tokens = tokens;
		_settings = configuration.GetSection("MockGarmin:Auth").Get<AuthSettings>() ?? new AuthSettings();
	}

	public AuthSettings Settings
	{
		get
		{
			lock (_gate)
			{
				return _settings;
			}
		}
	}

	public void Update(AuthPatch patch)
	{
		ArgumentNullException.ThrowIfNull(patch);
		lock (_gate)
		{
			_settings = patch.Apply(_settings);
		}
	}

	/// <summary>Issues a service ticket for a login that needs no MFA.</summary>
	/// <param name="service">The <c>service</c> query value of the login.</param>
	/// <returns>The ticket id.</returns>
	public string IssueTicket(string service) => IssueTicket(service, mfa: false);

	/// <summary>Opens an MFA challenge that lasts <see cref="ChallengeSeconds"/>.</summary>
	/// <param name="service">The <c>service</c> query value of the login.</param>
	/// <returns>The session cookie value.</returns>
	public string StartChallenge(string service)
	{
		var session = Hex(16);
		lock (_gate)
		{
			_challenges[session] = new Challenge(service, _time.GetUtcNow().AddSeconds(ChallengeSeconds));
		}

		return session;
	}

	/// <summary>Checks an MFA code. A right code consumes the challenge; a wrong one keeps it for a retry; an expired one is dropped.</summary>
	/// <param name="session">The session cookie value, if any.</param>
	/// <param name="code">The code the client sent.</param>
	/// <returns>The service ticket, or null when the verify is rejected.</returns>
	public string? Verify(string? session, string? code)
	{
		lock (_gate)
		{
			if (session is null || !_challenges.TryGetValue(session, out var challenge))
			{
				return null;
			}

			if (_time.GetUtcNow() >= challenge.ExpiresAt)
			{
				_challenges.Remove(session);
				return null;
			}

			if (!string.Equals(code, _settings.MfaCode, StringComparison.Ordinal))
			{
				return null;
			}

			_challenges.Remove(session);
			return IssueTicket(challenge.Service, mfa: true);
		}
	}

	/// <summary>Exchanges a service ticket. A ticket asked for another <c>service_url</c> stays valid.</summary>
	/// <param name="ticket">The ticket id.</param>
	/// <param name="service">The <c>service_url</c> the client sent.</param>
	/// <param name="clientId">The DI client id.</param>
	/// <returns>The new tokens, or null when the ticket is unknown, used or for another service.</returns>
	public TokenGrant? Exchange(string ticket, string service, string clientId)
	{
		lock (_gate)
		{
			if (!_tickets.TryGetValue(ticket, out var entry) || !string.Equals(entry.Service, service, StringComparison.Ordinal))
			{
				return null;
			}

			_tickets.Remove(ticket);
			var grant = Issue(clientId);
			if (!entry.Mfa)
			{
				return grant;
			}

			var expires = _time.GetUtcNow().AddDays(MfaTokenDays);
			return grant with { MfaToken = Hex(16), MfaExpiresAt = expires };
		}
	}

	/// <summary>Rotates a refresh token: the old one dies, a new pair is issued.</summary>
	/// <param name="refreshToken">The refresh token the client sent.</param>
	/// <param name="clientId">The DI client id.</param>
	/// <returns>The new tokens, or null when the token is unknown, used, revoked, expired or another client's.</returns>
	public TokenGrant? Refresh(string refreshToken, string clientId)
	{
		lock (_gate)
		{
			if (!_refreshTokens.TryGetValue(refreshToken, out var entry) || _time.GetUtcNow() >= entry.ExpiresAt || !string.Equals(entry.ClientId, clientId, StringComparison.Ordinal))
			{
				return null;
			}

			_refreshTokens.Remove(refreshToken);
			return Issue(clientId);
		}
	}

	/// <summary>Kills every refresh token and every access token this class issued; admin-seeded tokens stay.</summary>
	public void RevokeAll()
	{
		lock (_gate)
		{
			_refreshTokens.Clear();
			foreach (var token in _accessTokens)
			{
				_tokens.RemoveToken(token);
			}

			_accessTokens.Clear();
		}
	}

	private static string Hex(int bytes) => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(bytes));

	private string IssueTicket(string service, bool mfa)
	{
		var ticket = "ST-mock-" + Hex(16);
		lock (_gate)
		{
			_tickets[ticket] = new Ticket(service, mfa);
		}

		return ticket;
	}

	private TokenGrant Issue(string clientId)
	{
		var now = _time.GetUtcNow();
		var access = MockJwt.Create(clientId, now, _settings.AccessTokenLifetimeSeconds);
		var refresh = "mock-refresh-" + Hex(16);
		_tokens.AddToken(access, now.AddSeconds(_settings.AccessTokenLifetimeSeconds));
		_accessTokens.Add(access);
		_refreshTokens[refresh] = new RefreshToken(clientId, now.AddSeconds(_settings.RefreshTokenLifetimeSeconds));
		return new TokenGrant(access, refresh, _settings.AccessTokenLifetimeSeconds, null, null);
	}

	private sealed record Challenge(string Service, DateTimeOffset ExpiresAt);

	private sealed record Ticket(string Service, bool Mfa);

	private sealed record RefreshToken(string ClientId, DateTimeOffset ExpiresAt);
}
