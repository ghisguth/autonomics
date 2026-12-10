using Autonomics.Garmin.Auth;

using Shouldly;

using Xunit;

namespace Autonomics.Garmin.Tests;

public sealed class GarminEndpointsTests
{
	[Fact]
	public void EndpointsShouldComposeFromBaseUrlsAndDefaultToGarmin()
	{
		// Arrange
		var defaults = new GarminBaseUrls();
		var mock = new Uri("https://mock.example:8443/some/path");
		var custom = new GarminBaseUrls { Sso = mock, DiAuth = mock, ConnectApi = mock };

		// Act
		var real = new GarminEndpoints(defaults);
		var local = new GarminEndpoints(custom);

		// Assert
		GarminBaseUrls.Section.ShouldBe("Garmin:BaseUrls");
		defaults.Sso.ShouldBe(new Uri("https://sso.garmin.com"));
		defaults.DiAuth.ShouldBe(new Uri("https://diauth.garmin.com"));
		defaults.ConnectApi.ShouldBe(new Uri("https://connectapi.garmin.com"));
		real.LoginUri.ToString().ShouldBe("https://sso.garmin.com/mobile/api/login?clientId=GCM_IOS_DARK&locale=en-US&service=https%3A%2F%2Fmobile.integration.garmin.com%2Fgcm%2Fios");
		real.MfaVerifyUri.ToString().ShouldBe("https://sso.garmin.com/mobile/api/mfa/verifyCode?clientId=GCM_IOS_DARK&locale=en-US&service=https%3A%2F%2Fmobile.integration.garmin.com%2Fgcm%2Fios");
		real.DiTokenUri.ToString().ShouldBe("https://diauth.garmin.com/di-oauth2-service/oauth/token");
		real.SocialProfileUri.ToString().ShouldBe("https://connectapi.garmin.com/userprofile-service/socialProfile");
		real.SsoOrigin.ShouldBe("https://sso.garmin.com");

		// A base URL is an origin: a path on it is dropped, the port kept.
		local.LoginUri.GetLeftPart(UriPartial.Path).ShouldBe("https://mock.example:8443/mobile/api/login");
		local.MfaVerifyUri.GetLeftPart(UriPartial.Path).ShouldBe("https://mock.example:8443/mobile/api/mfa/verifyCode");
		local.DiTokenUri.ToString().ShouldBe("https://mock.example:8443/di-oauth2-service/oauth/token");
		local.SocialProfileUri.ToString().ShouldBe("https://mock.example:8443/userprofile-service/socialProfile");
		local.SsoOrigin.ShouldBe("https://mock.example:8443");
	}
}
