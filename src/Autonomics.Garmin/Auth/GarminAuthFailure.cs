namespace Autonomics.Garmin.Auth;

/// <summary>Why a login, an MFA verify or a refresh did not produce tokens. M2.5 turns it into the status Failed, Expired or unchanged.</summary>
public enum GarminAuthFailure
{
	/// <summary>Garmin said the e-mail or password is wrong.</summary>
	InvalidCredentials,

	/// <summary>Garmin answered the MFA code with a JSON verdict other than success.</summary>
	MfaRejected,

	/// <summary>The challenge is unknown, used, expired or its client was disposed; no request was sent.</summary>
	MfaExpired,

	/// <summary>Garmin throttled the request (HTTP 429, also one buried in a JSON body).</summary>
	RateLimited,

	/// <summary>A bot challenge (Cloudflare) answered instead of Garmin.</summary>
	Blocked,

	/// <summary>Garmin answered its own HTML error page on a 5xx without a cf-mitigated header: Garmin is down.</summary>
	Outage,

	/// <summary>The DI-OAuth2 exchange or refresh was refused (every client id, or the refresh grant).</summary>
	Rejected,

	/// <summary>A reply this code does not know: non-JSON, a 200 without tokens, a transport error.</summary>
	Unexpected,

	/// <summary>The session is Connected; the request was refused and Garmin was not contacted. The client never returns it and it is never stored.</summary>
	AlreadyConnected,
}
