using Autonomics.Garmin.Auth;

using Shouldly;

using Xunit;

namespace Autonomics.Garmin.Tests;

public sealed class GarminEndpointsTests
{
	[Fact]
	public void EndpointsShouldComposeFromBaseUrls()
	{
		// Arrange
		var mock = new Uri("https://mock.example:8443/some/path");
		var custom = new GarminBaseUrls { Sso = mock, DiAuth = mock, ConnectApi = mock };

		// Act
		var local = new GarminEndpoints(custom);

		// Assert
		GarminBaseUrls.Section.ShouldBe("Garmin:BaseUrls");

		// A base URL is an origin: a path on it is dropped, the port kept.
		local.LoginUri.ToString().ShouldBe("https://mock.example:8443/mobile/api/login?clientId=GCM_IOS_DARK&locale=en-US&service=https%3A%2F%2Fmobile.integration.garmin.com%2Fgcm%2Fios");
		local.MfaVerifyUri.GetLeftPart(UriPartial.Path).ShouldBe("https://mock.example:8443/mobile/api/mfa/verifyCode");
		local.DiTokenUri.ToString().ShouldBe("https://mock.example:8443/di-oauth2-service/oauth/token");
		local.SocialProfileUri.ToString().ShouldBe("https://mock.example:8443/userprofile-service/socialProfile");
		local.SsoOrigin.ShouldBe("https://mock.example:8443");
	}

	[Fact]
	public void NoOriginShouldDefaultToAGarminHost()
	{
		// Arrange
		var urls = new GarminBaseUrls();

		// Act
		var thrown = Should.Throw<ArgumentException>(() => Create(urls));

		// Assert
		urls.Sso.ShouldBeNull();
		urls.DiAuth.ShouldBeNull();
		urls.ConnectApi.ShouldBeNull();
		thrown.Message.ShouldNotBeNullOrEmpty();
	}

	[Theory]
	[InlineData("Sso", null)]
	[InlineData("DiAuth", null)]
	[InlineData("ConnectApi", null)]
	[InlineData("Sso", "/relative")]
	[InlineData("DiAuth", "/relative")]
	[InlineData("ConnectApi", "/relative")]
	[InlineData("Sso", "ftp://mock.example")]
	[InlineData("DiAuth", "ftp://mock.example")]
	[InlineData("ConnectApi", "ftp://mock.example")]
	public void AMissingRelativeOrNonHttpOriginShouldBeRefused(string which, string? value)
	{
		// Arrange
		var good = new Uri("https://mock.example");
		var urls = new GarminBaseUrls { Sso = good, DiAuth = good, ConnectApi = good };
		var bad = value is null ? null : new Uri(value, UriKind.RelativeOrAbsolute);
		switch (which)
		{
			case "Sso":
				urls.Sso = bad;
				break;
			case "DiAuth":
				urls.DiAuth = bad;
				break;
			default:
				urls.ConnectApi = bad;
				break;
		}

		// Act
		var thrown = Should.Throw<ArgumentException>(() => Create(urls));

		// Assert
		thrown.Message.ShouldContain(which);
	}

	private static GarminEndpoints Create(GarminBaseUrls urls) => new(urls);
}
