using System;

namespace Autonomics.Garmin.Auth;

/// <summary>The three Garmin origins (SSO, DI-OAuth2, Connect API). The defaults are the real hosts; a deployment that talks to MockGarmin sets all three to the mock's origin under <see cref="Section"/>. A value is an origin: any path is dropped.</summary>
public sealed class GarminBaseUrls
{
	public const string Section = "Garmin:BaseUrls";

	public Uri Sso { get; set; } = new("https://sso.garmin.com");

	public Uri DiAuth { get; set; } = new("https://diauth.garmin.com");

	public Uri ConnectApi { get; set; } = new("https://connectapi.garmin.com");
}
