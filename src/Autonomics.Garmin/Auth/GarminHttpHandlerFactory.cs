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
}
