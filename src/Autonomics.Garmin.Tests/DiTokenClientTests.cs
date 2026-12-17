using Autonomics.Garmin.Auth;
using Autonomics.Testing;

using Microsoft.Extensions.Time.Testing;

using Shouldly;

using Xunit;

namespace Autonomics.Garmin.Tests;

public sealed class DiTokenClientTests
{
	private const string TokenUrl = "https://diauth.mock.example/di-oauth2-service/oauth/token";

	[Fact]
	public async Task ExchangeShouldPostTheServiceTicketFormWithBasicAuthAsync()
	{
		// Arrange
		var access = Jwts.Make("GARMIN_CONNECT_MOBILE_ANDROID_DI_2025Q2", 1000, 1000 + 3600);
		using var stub = new StubHandler();
		stub.Enqueue(TokenUrl, 200, $"{{\"access_token\":\"{access}\",\"refresh_token\":\"REFRESH-SENTINEL\",\"expires_in\":3600}}");
		using var client = new HttpClient(stub);

		// Act
		var reply = await new DiTokenClient(client, TestEndpoints.Default, new FakeTimeProvider()).ExchangeAsync("ST-TICKET", TestContext.Current.CancellationToken);

		// Assert
		var request = stub.Requests.ShouldHaveSingleItem();
		request.Method.ShouldBe("POST");
		request.ContentType.ShouldBe("application/x-www-form-urlencoded");
		request.Headers["Authorization"].ShouldBe("Basic " + Convert.ToBase64String("GARMIN_CONNECT_MOBILE_ANDROID_DI_2025Q2:"u8));
		request.Headers["User-Agent"].ShouldBe("GCM-Android-5.23");
		request.Body.ShouldContain("client_id=GARMIN_CONNECT_MOBILE_ANDROID_DI_2025Q2");
		request.Body.ShouldContain("service_ticket=ST-TICKET");
		request.Body.ShouldContain("grant_type=https%3A%2F%2Fconnectapi.garmin.com%2Fdi-oauth2-service%2Foauth%2Fgrant%2Fservice_ticket");
		request.Body.ShouldContain("service_url=https%3A%2F%2Fmobile.integration.garmin.com%2Fgcm%2Fios");
		reply.Step.Outcome.ShouldBe(StepOutcome.Success);
		reply.Tokens!.AccessToken.ShouldBe(access);
		reply.Tokens.RefreshToken.ShouldBe("REFRESH-SENTINEL");
		reply.Tokens.ToString().ShouldNotContain("REFRESH-SENTINEL");
		reply.Tokens.ToString().ShouldNotContain(access);
		reply.ClientId.ShouldBe("GARMIN_CONNECT_MOBILE_ANDROID_DI_2025Q2");
		reply.Tried.ShouldBe(1);
		reply.Keys.ShouldBe(["access_token", "refresh_token", "expires_in"]);
		reply.AccessLifetime.ShouldBe("3600");
		reply.RefreshLifetime.ShouldBe("opaque");
		reply.NewRefresh.ShouldBeTrue();
	}

	[Fact]
	public async Task ExchangeShouldMoveToTheNextClientIdOnA400Async()
	{
		// Arrange
		using var stub = new StubHandler();
		stub
			.Enqueue(TokenUrl, 400, "{\"error\":\"invalid_client\"}")
			.Enqueue(TokenUrl, 400, "{}")
			.Enqueue(TokenUrl, 200, "{\"access_token\":\"opaque-access\"}");
		using var client = new HttpClient(stub);

		// Act
		var reply = await new DiTokenClient(client, TestEndpoints.Default, new FakeTimeProvider()).ExchangeAsync("ST", TestContext.Current.CancellationToken);

		// Assert
		reply.Step.Outcome.ShouldBe(StepOutcome.Success);
		reply.Tried.ShouldBe(3);
		reply.ClientId.ShouldBe("GARMIN_CONNECT_MOBILE_ANDROID_DI");
		stub.Requests.Select(r => r.Body.Split('&')[0]).ShouldBe(
		[
			"client_id=GARMIN_CONNECT_MOBILE_ANDROID_DI_2025Q2",
			"client_id=GARMIN_CONNECT_MOBILE_ANDROID_DI_2024Q4",
			"client_id=GARMIN_CONNECT_MOBILE_ANDROID_DI",
		]);
		reply.NewRefresh.ShouldBeFalse();
		reply.AccessLifetime.ShouldBe("opaque");
	}

	[Fact]
	public async Task ExchangeShouldStopOnA429Async()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(TokenUrl, 400, "{}").Enqueue(TokenUrl, 429, "{}");
		using var client = new HttpClient(stub);

		// Act
		var reply = await new DiTokenClient(client, TestEndpoints.Default, new FakeTimeProvider()).ExchangeAsync("ST", TestContext.Current.CancellationToken);

		// Assert
		reply.Step.Outcome.ShouldBe(StepOutcome.RateLimited);
		reply.Tried.ShouldBe(2);
		stub.Requests.Count.ShouldBe(2);
	}

	[Fact]
	public async Task ExchangeShouldBeRejectedWhenEveryClientIdFailsAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		for (var i = 0; i < 4; i++)
		{
			stub.Enqueue(TokenUrl, 400, "{}");
		}

		using var client = new HttpClient(stub);

		// Act
		var reply = await new DiTokenClient(client, TestEndpoints.Default, new FakeTimeProvider()).ExchangeAsync("ST", TestContext.Current.CancellationToken);

		// Assert
		reply.Step.Outcome.ShouldBe(StepOutcome.Rejected);
		reply.Tried.ShouldBe(4);
		reply.Tokens.ShouldBeNull();
	}

	[Fact]
	public async Task ExchangeShouldBeBlockedWhenAnAttemptGetsAnHtmlChallengeAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		for (var i = 0; i < 4; i++)
		{
			stub.Enqueue(TokenUrl, 403, "<html><title>Attention Required</title></html>", "text/html", ("cf-mitigated", "challenge"));
		}

		using var client = new HttpClient(stub);

		// Act
		var reply = await new DiTokenClient(client, TestEndpoints.Default, new FakeTimeProvider()).ExchangeAsync("ST", TestContext.Current.CancellationToken);

		// Assert
		reply.Step.Outcome.ShouldBe(StepOutcome.Blocked);
		reply.Step.CfMitigated.ShouldBe("challenge");
	}

	[Fact]
	public async Task ExchangeShouldBeBlockedByACloudflareHeaderOnAJsonBodyAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		for (var i = 0; i < 4; i++)
		{
			stub.Enqueue(TokenUrl, 403, "{}", "application/json", ("cf-mitigated", "challenge"));
		}

		using var client = new HttpClient(stub);

		// Act
		var reply = await new DiTokenClient(client, TestEndpoints.Default, new FakeTimeProvider()).ExchangeAsync("ST", TestContext.Current.CancellationToken);

		// Assert
		reply.Step.Outcome.ShouldBe(StepOutcome.Blocked);
	}

	// passes-at-base: the exchange already answers Blocked; this locks the step shape the auth client's Outage mapping reads.
	[Fact]
	public async Task ExchangeShouldReportTheHtml503AnswerWhenEveryBlockIsAGarminErrorPageAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		for (var i = 0; i < 4; i++)
		{
			stub.Enqueue(TokenUrl, 503, TestHtml.ServiceUnavailableHtml, "text/html");
		}

		using var client = new HttpClient(stub);

		// Act
		var reply = await new DiTokenClient(client, TestEndpoints.Default, new FakeTimeProvider()).ExchangeAsync("ST", TestContext.Current.CancellationToken);

		// Assert
		reply.Step.Outcome.ShouldBe(StepOutcome.Blocked);
		reply.Step.Status.ShouldBe(503);
		reply.Step.Body.ShouldBe(BodyKind.Html);
		reply.Step.CfMitigated.ShouldBeNull();
	}

	[Fact]
	public async Task ExchangeShouldReportTheOutageStepWhenAJsonRefusalFollowsAnOutageAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(TokenUrl, 503, TestHtml.ServiceUnavailableHtml, "text/html");
		for (var i = 1; i < 4; i++)
		{
			stub.Enqueue(TokenUrl, 400, "{\"error\":\"invalid_client\"}");
		}

		using var client = new HttpClient(stub);

		// Act
		var reply = await new DiTokenClient(client, TestEndpoints.Default, new FakeTimeProvider()).ExchangeAsync("ST", TestContext.Current.CancellationToken);

		// Assert
		reply.Step.Outcome.ShouldBe(StepOutcome.Blocked);
		reply.Step.Status.ShouldBe(503);
		reply.Step.Body.ShouldBe(BodyKind.Html);
		reply.Tried.ShouldBe(4);
	}

	[Fact]
	public async Task ExchangeShouldReportTheOutageStepWhenATransportFailureFollowsTheOutagesAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		for (var i = 0; i < 3; i++)
		{
			stub.Enqueue(TokenUrl, 503, TestHtml.ServiceUnavailableHtml, "text/html");
		}

		stub.EnqueueTransportFailure(TokenUrl);

		using var client = new HttpClient(stub);

		// Act
		var reply = await new DiTokenClient(client, TestEndpoints.Default, new FakeTimeProvider()).ExchangeAsync("ST", TestContext.Current.CancellationToken);

		// Assert
		reply.Step.Outcome.ShouldBe(StepOutcome.Blocked);
		reply.Step.Status.ShouldBe(503);
		reply.Step.Body.ShouldBe(BodyKind.Html);
		reply.Tried.ShouldBe(4);
	}

	[Fact]
	public async Task ExchangeShouldReportTheOutageStepWhenAJson404FollowsTheOutagesAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		for (var i = 0; i < 3; i++)
		{
			stub.Enqueue(TokenUrl, 503, TestHtml.ServiceUnavailableHtml, "text/html");
		}

		stub.Enqueue(TokenUrl, 404, "{}", "application/json");

		using var client = new HttpClient(stub);

		// Act
		var reply = await new DiTokenClient(client, TestEndpoints.Default, new FakeTimeProvider()).ExchangeAsync("ST", TestContext.Current.CancellationToken);

		// Assert
		reply.Step.Outcome.ShouldBe(StepOutcome.Blocked);
		reply.Step.Status.ShouldBe(503);
		reply.Step.Body.ShouldBe(BodyKind.Html);
		reply.Tried.ShouldBe(4);
	}

	[Fact]
	public async Task ExchangeShouldReportTheOutageStepWhenAJson500FollowsTheOutagesAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		for (var i = 0; i < 3; i++)
		{
			stub.Enqueue(TokenUrl, 503, TestHtml.ServiceUnavailableHtml, "text/html");
		}

		stub.Enqueue(TokenUrl, 500, "{}", "application/json");

		using var client = new HttpClient(stub);

		// Act
		var reply = await new DiTokenClient(client, TestEndpoints.Default, new FakeTimeProvider()).ExchangeAsync("ST", TestContext.Current.CancellationToken);

		// Assert
		reply.Step.Outcome.ShouldBe(StepOutcome.Blocked);
		reply.Step.Status.ShouldBe(503);
		reply.Step.Body.ShouldBe(BodyKind.Html);
		reply.Tried.ShouldBe(4);
	}

	[Fact]
	public async Task ExchangeShouldStayBlockedWhenACloudflareBlockSharesTheRunAnHtml503Async()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(TokenUrl, 403, "<html><title>Just a moment...</title></html>", "text/html", ("cf-mitigated", "challenge"));
		for (var i = 0; i < 3; i++)
		{
			stub.Enqueue(TokenUrl, 503, TestHtml.ServiceUnavailableHtml, "text/html");
		}

		using var client = new HttpClient(stub);

		// Act
		var reply = await new DiTokenClient(client, TestEndpoints.Default, new FakeTimeProvider()).ExchangeAsync("ST", TestContext.Current.CancellationToken);

		// Assert
		reply.Step.Outcome.ShouldBe(StepOutcome.Blocked);
		reply.Step.Status.ShouldBe(403);
		reply.Step.CfMitigated.ShouldBe("challenge");
	}

	[Fact]
	public async Task ExchangeShouldStayBlockedWhenAnHtml4xxBlockSharesTheRunAnHtml503Async()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(TokenUrl, 403, "<html><title>Attention Required</title></html>", "text/html");
		for (var i = 0; i < 3; i++)
		{
			stub.Enqueue(TokenUrl, 503, TestHtml.ServiceUnavailableHtml, "text/html");
		}

		using var client = new HttpClient(stub);

		// Act
		var reply = await new DiTokenClient(client, TestEndpoints.Default, new FakeTimeProvider()).ExchangeAsync("ST", TestContext.Current.CancellationToken);

		// Assert
		reply.Step.Outcome.ShouldBe(StepOutcome.Blocked);
		reply.Step.Status.ShouldBe(403);
		reply.Step.CfMitigated.ShouldBeNull();
	}

	[Fact]
	public async Task ExchangeShouldReportUnexpectedWhenEveryAttemptFailsInTransportAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		for (var i = 0; i < 4; i++)
		{
			stub.EnqueueTransportFailure(TokenUrl);
		}

		using var client = new HttpClient(stub);

		// Act
		var reply = await new DiTokenClient(client, TestEndpoints.Default, new FakeTimeProvider()).ExchangeAsync("ST", TestContext.Current.CancellationToken);

		// Assert
		reply.Step.Outcome.ShouldBe(StepOutcome.Unexpected);
		reply.Step.Status.ShouldBe(0);
		reply.Tried.ShouldBe(4);
	}

	[Fact]
	public async Task RefreshShouldKeepTheOldRefreshTokenWhenNoneComesBackAsync()
	{
		// Arrange
		var fresh = Jwts.Make("GARMIN_CONNECT_MOBILE_ANDROID_DI_2024Q4", 5000, 5000 + 7200);
		using var stub = new StubHandler();
		stub.Enqueue(TokenUrl, 200, $"{{\"access_token\":\"{fresh}\"}}");
		using var client = new HttpClient(stub);
		var tokens = new GarminTokenSet("old-access", "OLD-REFRESH", "GARMIN_CONNECT_MOBILE_ANDROID_DI", DateTimeOffset.UnixEpoch);

		// Act
		var reply = await new DiTokenClient(client, TestEndpoints.Default, new FakeTimeProvider()).RefreshAsync(tokens, TestContext.Current.CancellationToken);

		// Assert
		var request = stub.Requests.ShouldHaveSingleItem();
		request.Headers["Authorization"].ShouldBe("Basic " + Convert.ToBase64String("GARMIN_CONNECT_MOBILE_ANDROID_DI:"u8));
		request.Body.ShouldContain("grant_type=refresh_token");
		request.Body.ShouldContain("client_id=GARMIN_CONNECT_MOBILE_ANDROID_DI");
		request.Body.ShouldContain("refresh_token=OLD-REFRESH");
		reply.Step.Step.ShouldBe("di-refresh");
		reply.Step.Outcome.ShouldBe(StepOutcome.Success);
		reply.Tokens!.AccessToken.ShouldBe(fresh);
		reply.Tokens.RefreshToken.ShouldBe("OLD-REFRESH");
		reply.Tokens.ClientId.ShouldBe("GARMIN_CONNECT_MOBILE_ANDROID_DI_2024Q4");
		reply.NewRefresh.ShouldBeFalse();
		reply.AccessLifetime.ShouldBe("7200");
	}

	[Fact]
	public async Task RefreshShouldRotateTheRefreshTokenWhenOneComesBackAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(TokenUrl, 200, "{\"access_token\":\"a\",\"refresh_token\":\"NEW\"}");
		using var client = new HttpClient(stub);

		// Act
		var reply = await new DiTokenClient(client, TestEndpoints.Default, new FakeTimeProvider()).RefreshAsync(new GarminTokenSet("x", "OLD", "CID", DateTimeOffset.UnixEpoch), TestContext.Current.CancellationToken);

		// Assert
		reply.Tokens!.RefreshToken.ShouldBe("NEW");
		reply.NewRefresh.ShouldBeTrue();
	}

	[Fact]
	public async Task RefreshShouldBeRejectedOn401Async()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(TokenUrl, 401, "{\"error\":\"invalid_grant\"}");
		using var client = new HttpClient(stub);

		// Act
		var reply = await new DiTokenClient(client, TestEndpoints.Default, new FakeTimeProvider()).RefreshAsync(new GarminTokenSet("x", "OLD", "CID", DateTimeOffset.UnixEpoch), TestContext.Current.CancellationToken);

		// Assert
		reply.Step.Outcome.ShouldBe(StepOutcome.Rejected);
		reply.Tokens.ShouldBeNull();
	}

	[Fact]
	public async Task ConnectCheckShouldSendBearerAndAcceptAJsonObjectAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue("https://connectapi.mock.example/userprofile-service/socialProfile", 200, "{\"displayName\":\"NAME-SENTINEL\"}");
		using var client = new HttpClient(stub);

		// Act
		var step = await new ConnectCheck(client, TestEndpoints.Default, new FakeTimeProvider()).GetSocialProfileAsync(new GarminTokenSet("ACCESS", "R", "CID", DateTimeOffset.UnixEpoch), TestContext.Current.CancellationToken);

		// Assert
		var request = stub.Requests.ShouldHaveSingleItem();
		request.Method.ShouldBe("GET");
		request.Headers["Authorization"].ShouldBe("Bearer ACCESS");
		request.Headers["X-Garmin-Client-Platform"].ShouldBe("Android");
		step.Step.ShouldBe("api-get");
		step.Outcome.ShouldBe(StepOutcome.Success);
		step.Body.ShouldBe(BodyKind.Json);
		step.ToString().ShouldNotContain("NAME-SENTINEL");
	}

	[Theory]
	[InlineData(401, "{}", "application/json", StepOutcome.Rejected)]
	[InlineData(429, "{}", "application/json", StepOutcome.RateLimited)]
	[InlineData(403, "<html></html>", "text/html", StepOutcome.Blocked)]
	[InlineData(200, "[1]", "application/json", StepOutcome.Unexpected)]
	[InlineData(500, "{}", "application/json", StepOutcome.Unexpected)]
	public async Task ConnectCheckShouldMapFailuresAsync(int status, string body, string contentType, StepOutcome expected)
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue("https://connectapi.mock.example/userprofile-service/socialProfile", status, body, contentType);
		using var client = new HttpClient(stub);

		// Act
		var step = await new ConnectCheck(client, TestEndpoints.Default, new FakeTimeProvider()).GetSocialProfileAsync(new GarminTokenSet("A", null, "CID", DateTimeOffset.UnixEpoch), TestContext.Current.CancellationToken);

		// Assert
		step.Outcome.ShouldBe(expected);
	}
}
