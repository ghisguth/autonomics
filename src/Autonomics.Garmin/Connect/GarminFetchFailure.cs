namespace Autonomics.Garmin.Connect;

/// <summary>Why one Connect call returned no data.</summary>
public enum GarminFetchFailure
{
	/// <summary>Garmin answered 429; the session stops.</summary>
	RateLimited,

	/// <summary>A Cloudflare challenge (any <c>cf-mitigated</c> answer) or an HTML error page on a 4xx; the session stops.</summary>
	Blocked,

	/// <summary>An HTML error page on a 5xx without <c>cf-mitigated</c>: Garmin is down, not blocking; the session stops.</summary>
	Outage,

	/// <summary>A 401 that one forced refresh did not cure; the session stops.</summary>
	Unauthorized,

	/// <summary>Any other 4xx.</summary>
	Rejected,

	/// <summary>A 5xx.</summary>
	ServerError,

	/// <summary>A transport error or the 30 s timeout.</summary>
	Transport,

	/// <summary>A reply that is not what the endpoint returns, or a call the client cannot form.</summary>
	Unexpected,

	/// <summary>The day's summary is masked by Garmin's privacy setting; storing it would overwrite good data with nulls.</summary>
	PrivacyProtected,
}
