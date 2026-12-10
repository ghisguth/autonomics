using System;
using System.Net;
using System.Net.Http;

namespace Autonomics.Garmin.Auth;

/// <summary>The one handler of a probe run. There is no IHttpClientFactory in this repo (no Microsoft.Extensions.Http package), and the run needs exactly one cookie container shared by the SSO login and the MFA verify.</summary>
public static class GarminHttpHandlerFactory
{
	public static SocketsHttpHandler Create() => new()
	{
		UseCookies = true,
		CookieContainer = new CookieContainer(),
		AllowAutoRedirect = false,
		AutomaticDecompression = DecompressionMethods.All,
	};

	/// <summary>The handler of the Connect client: no cookies (the API session refuses them), at most 3 redirects (.NET drops the Authorization header on one), and a pooled connection that is replaced every 5 minutes. It talks to the configured Garmin hosts, so no test creates it.</summary>
	/// <returns>A new handler that the Connect client owns.</returns>
	public static SocketsHttpHandler CreateConnect() => new()
	{
		UseCookies = false,
		AllowAutoRedirect = true,
		MaxAutomaticRedirections = 3,
		AutomaticDecompression = DecompressionMethods.All,
		PooledConnectionLifetime = TimeSpan.FromMinutes(5),
	};
}
