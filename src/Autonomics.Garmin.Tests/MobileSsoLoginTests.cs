using Autonomics.Garmin.Auth;
using Autonomics.Testing;

using Microsoft.Extensions.Time.Testing;

using Shouldly;

using Xunit;

namespace Autonomics.Garmin.Tests;

public sealed class MobileSsoLoginTests
{
	private const string LoginUrl = "https://sso.mock.example/mobile/api/login";
	private const string MfaUrl = "https://sso.mock.example/mobile/api/mfa/verifyCode";

	[Fact]
	public async Task LoginShouldPostTheIosMobileRequestAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(LoginUrl, 200, "{\"responseStatus\":{\"type\":\"SUCCESSFUL\"},\"serviceTicketId\":\"ST-TICKET\"}");
		using var client = new HttpClient(stub);
		var login = new MobileSsoLogin(client, TestEndpoints.Default, new FakeTimeProvider());

		// Act
		var reply = await login.LoginAsync("dev@example.com", "pw-sentinel", TestContext.Current.CancellationToken);

		// Assert
		var request = stub.Requests.ShouldHaveSingleItem();
		request.Method.ShouldBe("POST");
		request.Uri.Query.ShouldBe("?clientId=GCM_IOS_DARK&locale=en-US&service=https%3A%2F%2Fmobile.integration.garmin.com%2Fgcm%2Fios");
		request.ContentType.ShouldBe("application/json");
		request.Headers["User-Agent"].ShouldContain("iPhone");
		request.Headers["Origin"].ShouldBe("https://sso.mock.example");
		var json = System.Text.Json.Nodes.JsonNode.Parse(request.Body)!.AsObject();
		json.Select(p => p.Key).ShouldBe(["username", "password", "rememberMe", "captchaToken"]);
		json["username"]!.GetValue<string>().ShouldBe("dev@example.com");
		json["rememberMe"]!.GetValue<bool>().ShouldBeTrue();
		json["captchaToken"]!.GetValue<string>().ShouldBe(string.Empty);
		reply.Step.Outcome.ShouldBe(StepOutcome.Success);
		reply.Step.Result.ShouldBe("SUCCESSFUL");
		reply.Ticket.ShouldBe("ST-TICKET");
		reply.ToString().ShouldNotContain("ST-TICKET");
	}

	[Fact]
	public async Task LoginShouldReportMfaWithTheLastMethodAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(LoginUrl, 200, "{\"responseStatus\":{\"type\":\"MFA_REQUIRED\"},\"customerMfaInfo\":{\"mfaLastMethodUsed\":\"sms\"}}");
		using var client = new HttpClient(stub);

		// Act
		var reply = await new MobileSsoLogin(client, TestEndpoints.Default, new FakeTimeProvider()).LoginAsync("dev@example.com", "pw", TestContext.Current.CancellationToken);

		// Assert
		reply.Step.Outcome.ShouldBe(StepOutcome.MfaRequired);
		reply.MfaMethod.ShouldBe("sms");
		reply.Ticket.ShouldBeNull();
	}

	[Fact]
	public async Task LoginShouldDefaultTheMfaMethodToEmailAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(LoginUrl, 200, "{\"responseStatus\":{\"type\":\"MFA_REQUIRED\"}}");
		using var client = new HttpClient(stub);

		// Act
		var reply = await new MobileSsoLogin(client, TestEndpoints.Default, new FakeTimeProvider()).LoginAsync("dev@example.com", "pw", TestContext.Current.CancellationToken);

		// Assert
		reply.MfaMethod.ShouldBe("email");
	}

	[Fact]
	public async Task LoginShouldReportInvalidCredentialsAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(LoginUrl, 200, "{\"responseStatus\":{\"type\":\"INVALID_USERNAME_PASSWORD\"}}");
		using var client = new HttpClient(stub);

		// Act
		var reply = await new MobileSsoLogin(client, TestEndpoints.Default, new FakeTimeProvider()).LoginAsync("dev@example.com", "pw", TestContext.Current.CancellationToken);

		// Assert
		reply.Step.Outcome.ShouldBe(StepOutcome.InvalidCredentials);
		reply.Step.Result.ShouldBe("INVALID_USERNAME_PASSWORD");
	}

	[Fact]
	public async Task LoginShouldReportHttp429AsRateLimitedAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(LoginUrl, 429, "{}");
		using var client = new HttpClient(stub);

		// Act
		var reply = await new MobileSsoLogin(client, TestEndpoints.Default, new FakeTimeProvider()).LoginAsync("dev@example.com", "pw", TestContext.Current.CancellationToken);

		// Assert
		reply.Step.Outcome.ShouldBe(StepOutcome.RateLimited);
		reply.Step.Status.ShouldBe(429);
	}

	[Fact]
	public async Task LoginShouldReportAJson429AsRateLimitedAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(LoginUrl, 200, "{\"error\":{\"status-code\":\"429\"}}");
		using var client = new HttpClient(stub);

		// Act
		var reply = await new MobileSsoLogin(client, TestEndpoints.Default, new FakeTimeProvider()).LoginAsync("dev@example.com", "pw", TestContext.Current.CancellationToken);

		// Assert
		reply.Step.Outcome.ShouldBe(StepOutcome.RateLimited);
	}

	[Fact]
	public async Task LoginShouldReportAnHtmlChallengeAsBlockedAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(LoginUrl, 403, "<html><head><title>Just a moment...</title></head><body>BODY-MARKER</body></html>", "text/html", ("cf-mitigated", "challenge"), ("server", "cloudflare"));
		using var client = new HttpClient(stub);

		// Act
		var reply = await new MobileSsoLogin(client, TestEndpoints.Default, new FakeTimeProvider()).LoginAsync("dev@example.com", "pw", TestContext.Current.CancellationToken);

		// Assert
		reply.Step.Outcome.ShouldBe(StepOutcome.Blocked);
		reply.Step.Body.ShouldBe(BodyKind.Html);
		reply.Step.Status.ShouldBe(403);
		reply.Step.CfMitigated.ShouldBe("challenge");
		reply.Step.Server.ShouldBe("cloudflare");
		reply.Step.Title.ShouldBe("Just a moment...");
	}

	[Fact]
	public async Task LoginShouldReportACloudflareMitigatedJsonResponseAsBlockedAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(LoginUrl, 403, "{}", "application/json", ("cf-mitigated", "challenge"));
		using var client = new HttpClient(stub);

		// Act
		var reply = await new MobileSsoLogin(client, TestEndpoints.Default, new FakeTimeProvider()).LoginAsync("dev@example.com", "pw", TestContext.Current.CancellationToken);

		// Assert
		reply.Step.Outcome.ShouldBe(StepOutcome.Blocked);
	}

	[Fact]
	public async Task LoginShouldReplaceAnOddServerHeaderWithOtherAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(LoginUrl, 429, "{}", "application/json", ("server", new string('x', 41)));
		using var client = new HttpClient(stub);

		// Act
		var reply = await new MobileSsoLogin(client, TestEndpoints.Default, new FakeTimeProvider()).LoginAsync("dev@example.com", "pw", TestContext.Current.CancellationToken);

		// Assert
		reply.Step.Server.ShouldBe("other");
	}

	[Fact]
	public async Task LoginShouldReportAnUnknownJsonTypeAsUnexpectedAndPrintOnlyASafeResultAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(LoginUrl, 200, "{\"responseStatus\":{\"type\":\"not a code, dev@example.com\"}}");
		using var client = new HttpClient(stub);

		// Act
		var reply = await new MobileSsoLogin(client, TestEndpoints.Default, new FakeTimeProvider()).LoginAsync("dev@example.com", "pw", TestContext.Current.CancellationToken);

		// Assert
		reply.Step.Outcome.ShouldBe(StepOutcome.Unexpected);
		reply.Step.Result.ShouldBeNull();
	}

	[Fact]
	public async Task VerifyMfaShouldPostTheCodeThroughTheSameClientAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub
			.Enqueue(LoginUrl, 200, "{\"responseStatus\":{\"type\":\"MFA_REQUIRED\"},\"customerMfaInfo\":{\"mfaLastMethodUsed\":\"email\"}}")
			.Enqueue(MfaUrl, 200, "{\"responseStatus\":{\"type\":\"SUCCESSFUL\"},\"serviceTicketId\":\"ST-MFA\"}");
		using var client = new HttpClient(stub);
		var login = new MobileSsoLogin(client, TestEndpoints.Default, new FakeTimeProvider());
		var first = await login.LoginAsync("dev@example.com", "pw", TestContext.Current.CancellationToken);

		// Act
		var second = await login.VerifyMfaAsync(first.MfaMethod!, "123456", TestContext.Current.CancellationToken);

		// Assert
		second.Step.Step.ShouldBe("mfa-verify");
		second.Step.Outcome.ShouldBe(StepOutcome.Success);
		second.Ticket.ShouldBe("ST-MFA");
		var request = stub.Requests[1];
		request.Uri.Query.ShouldBe(stub.Requests[0].Uri.Query);
		var json = System.Text.Json.Nodes.JsonNode.Parse(request.Body)!.AsObject();
		json["mfaMethod"]!.GetValue<string>().ShouldBe("email");
		json["mfaVerificationCode"]!.GetValue<string>().ShouldBe("123456");
		json["rememberMyBrowser"]!.GetValue<bool>().ShouldBeTrue();
		json["mfaSetup"]!.GetValue<bool>().ShouldBeFalse();
		json["reconsentList"]!.AsArray().Count.ShouldBe(0);
	}

	[Fact]
	public void HandlerFactoryShouldKeepCookiesAndNotFollowRedirects()
	{
		// Act
		using var handler = GarminHttpHandlerFactory.Create();

		// Assert
		handler.UseCookies.ShouldBeTrue();
		handler.CookieContainer.ShouldNotBeNull();
		handler.AllowAutoRedirect.ShouldBeFalse();
		handler.AutomaticDecompression.ShouldBe(System.Net.DecompressionMethods.All);
	}
}
