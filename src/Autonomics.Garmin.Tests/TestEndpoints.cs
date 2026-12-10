using Autonomics.Garmin.Auth;

namespace Autonomics.Garmin.Tests;

/// <summary>Made-up origins (<c>mock.example</c>) that a stub handler answers by URL; no test ever names a Garmin host or sends a request to one.</summary>
internal static class TestEndpoints
{
	public static GarminBaseUrls BaseUrls { get; } = new()
	{
		Sso = new Uri("https://sso.mock.example"),
		DiAuth = new Uri("https://diauth.mock.example"),
		ConnectApi = new Uri("https://connectapi.mock.example"),
	};

	public static GarminEndpoints Default { get; } = new(BaseUrls);
}
