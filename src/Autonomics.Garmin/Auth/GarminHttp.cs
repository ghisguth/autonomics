using System;
using System.Net.Http;

namespace Autonomics.Garmin.Auth;

/// <summary>The one way a Garmin HTTP client is made (30 s timeout, HTTP/1.1), shared by the auth client and the probe.</summary>
public static class GarminHttp
{
	/// <summary>Creates a client over a handler that the caller owns and disposes.</summary>
	/// <param name="handler">The handler (it keeps the cookie jar of the session).</param>
	/// <returns>The client.</returns>
	public static HttpClient CreateClient(HttpMessageHandler handler)
	{
		ArgumentNullException.ThrowIfNull(handler);
		return new HttpClient(handler, disposeHandler: false)
		{
			Timeout = TimeSpan.FromSeconds(30),
			DefaultRequestVersion = System.Net.HttpVersion.Version11,
		};
	}
}
