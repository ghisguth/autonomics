using System.Net;

using Microsoft.AspNetCore.Mvc.Testing;

using Shouldly;

using Xunit;

namespace Autonomics.MockGarmin.Tests;

public sealed class SsoLoginTests
{
	[Fact]
	public async Task LoginShouldReturnAServiceTicketAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateSsoClient();

		var reply = await client.LoginAsync();

		reply.Status.ShouldBe(HttpStatusCode.OK);
		reply.Keys.ShouldBe(["responseStatus", "serviceTicketId"]);
		reply.String("responseStatus", "type").ShouldBe("SUCCESSFUL");
		reply.String("serviceTicketId")!.ShouldStartWith("ST-mock-");
		reply.Headers.Contains("Set-Cookie").ShouldBeFalse();
	}

	[Theory]
	[InlineData("someone@example.com", "mock-password")]
	[InlineData("dev@example.com", "wrong")]
	public async Task LoginShouldRejectWrongCredentialsAsync(string username, string password)
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateSsoClient();

		var reply = await client.LoginAsync(username, password);

		reply.Status.ShouldBe(HttpStatusCode.Unauthorized);
		reply.Keys.ShouldBe(["responseStatus"]);
		reply.String("responseStatus", "type").ShouldBe("INVALID_USERNAME_PASSWORD");
	}

	[Theory]
	[InlineData("?clientId=OTHER&locale=en-US&service=https%3A%2F%2Fmobile.integration.garmin.com%2Fgcm%2Fios")]
	[InlineData("?clientId=GCM_IOS_DARK&locale=en-US")]
	[InlineData("")]
	public async Task LoginShouldRejectAnInvalidRequestAsync(string query)
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateSsoClient();

		var reply = await client.LoginAsync(url: "/mobile/api/login" + query);

		reply.Status.ShouldBe(HttpStatusCode.BadRequest);
		reply.Keys.ShouldBe(["error"]);
		reply.String("error").ShouldBe("invalid_request");
	}

	[Fact]
	public async Task LoginShouldRequireMfaWhenConfiguredAsync()
	{
		await using var factory = new MockGarminFactory { Settings = new Dictionary<string, string> { ["MockGarmin:Auth:MfaRequired"] = "true", ["MockGarmin:Auth:MfaMethod"] = "phone" } };
		using var client = factory.CreateSsoClient();

		var reply = await client.LoginAsync();

		reply.Status.ShouldBe(HttpStatusCode.OK);
		reply.Keys.ShouldBe(["customerMfaInfo", "responseStatus"]);
		reply.String("responseStatus", "type").ShouldBe("MFA_REQUIRED");
		reply.String("customerMfaInfo", "mfaLastMethodUsed").ShouldBe("phone");
		var cookie = reply.Headers.GetValues("Set-Cookie").Single();
		cookie.ShouldStartWith("MOCK_SSO_SESSION=");
		cookie.ShouldContain("httponly", Case.Insensitive);
		cookie.ShouldContain("path=/", Case.Insensitive);
		cookie.ShouldNotContain("secure", Case.Insensitive);
	}

	[Fact]
	public async Task VerifyShouldReturnATicketAndConsumeTheChallengeAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateSsoClient();
		(await client.PutAuthAsync(new { mfaRequired = true })).Status.ShouldBe(HttpStatusCode.NoContent);
		(await client.LoginAsync()).String("responseStatus", "type").ShouldBe("MFA_REQUIRED");

		var verified = await client.VerifyAsync("123456");
		var again = await client.VerifyAsync("123456");

		verified.Status.ShouldBe(HttpStatusCode.OK);
		verified.Keys.ShouldBe(["responseStatus", "serviceTicketId"]);
		verified.String("responseStatus", "type").ShouldBe("SUCCESSFUL");
		verified.String("serviceTicketId")!.ShouldStartWith("ST-mock-");
		again.Status.ShouldBe(HttpStatusCode.Unauthorized);
		again.String("responseStatus", "type").ShouldBe("INVALID_MFA_CODE");
	}

	[Fact]
	public async Task VerifyWithAWrongCodeShouldKeepTheChallengeAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateSsoClient();
		await client.PutAuthAsync(new { mfaRequired = true, mfaCode = "654321" });
		await client.LoginAsync();

		var wrong = await client.VerifyAsync("123456");
		var right = await client.VerifyAsync("654321");

		wrong.Status.ShouldBe(HttpStatusCode.Unauthorized);
		wrong.Keys.ShouldBe(["responseStatus"]);
		wrong.String("responseStatus", "type").ShouldBe("INVALID_MFA_CODE");
		right.Status.ShouldBe(HttpStatusCode.OK);
	}

	[Fact]
	public async Task VerifyWithoutOrWithAnUnknownCookieShouldBeRejectedAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
		await client.PutAuthAsync(new { mfaRequired = true });
		await client.LoginAsync();
		using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(AuthApi.VerifyUrl, UriKind.Relative)) { Content = JsonContent.Create(new { mfaVerificationCode = "123456" }) };
		request.Headers.Add("Cookie", "MOCK_SSO_SESSION=unknown");

		var anonymous = await client.VerifyAsync("123456");
		var unknown = await AuthApi.ReadAsync(client, request);

		anonymous.Status.ShouldBe(HttpStatusCode.Unauthorized);
		anonymous.String("responseStatus", "type").ShouldBe("INVALID_MFA_CODE");
		unknown.Status.ShouldBe(HttpStatusCode.Unauthorized);
		unknown.String("responseStatus", "type").ShouldBe("INVALID_MFA_CODE");
	}

	[Fact]
	public async Task VerifyShouldFailAfterFiveMinutesAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateSsoClient();
		await client.PutAuthAsync(new { mfaRequired = true });
		await client.LoginAsync();

		factory.Time.Advance(TimeSpan.FromMinutes(5));
		var late = await client.VerifyAsync("123456");

		late.Status.ShouldBe(HttpStatusCode.Unauthorized);
		late.String("responseStatus", "type").ShouldBe("INVALID_MFA_CODE");
	}

	[Fact]
	public async Task VerifyShouldWorkJustBeforeFiveMinutesAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateSsoClient();
		await client.PutAuthAsync(new { mfaRequired = true });
		await client.LoginAsync();

		factory.Time.Advance(TimeSpan.FromSeconds(299));

		(await client.VerifyAsync("123456")).Status.ShouldBe(HttpStatusCode.OK);
	}
}
