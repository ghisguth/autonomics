using System.Text.Json.Nodes;

using Autonomics.Garmin.Auth;
using Autonomics.Testing;

using Microsoft.Extensions.Time.Testing;

using Shouldly;

using Xunit;

namespace Autonomics.Garmin.Tests;

public sealed class GarminAuthClientTests
{
	private const string LoginUrl = "https://sso.mock.example/mobile/api/login";
	private const string VerifyUrl = "https://sso.mock.example/mobile/api/mfa/verifyCode";
	private const string TokenUrl = "https://diauth.mock.example/di-oauth2-service/oauth/token";
	private const string Email = "dev@example.com";
	private const string Password = "PASSWORD-SENTINEL";
	private const string ClientId = "GARMIN_CONNECT_MOBILE_ANDROID_DI_2025Q2";
	private const string LoginOk = """{"responseStatus":{"type":"SUCCESSFUL"},"serviceTicketId":"ST-TICKET-SENTINEL"}""";
	private const string LoginMfa = """{"responseStatus":{"type":"MFA_REQUIRED"},"customerMfaInfo":{"mfaLastMethodUsed":"email"}}""";
	private const string CloudflareHtml = "<html><head><title>Just a moment...</title></head><body>challenge</body></html>";

	private static readonly DateTimeOffset Now = new(2026, 12, 8, 8, 0, 0, TimeSpan.Zero);
	private static readonly long Exp = Now.AddHours(24).ToUnixTimeSeconds();
	private static readonly string Access = Jwts.Make(ClientId, Now.ToUnixTimeSeconds(), Exp);

	[Fact]
	public async Task LoginShouldConnectWithTheExchangedTokensAsync()
	{
		// Arrange
		using var rig = new Rig();
		rig.Stub.Enqueue(LoginUrl, 200, LoginOk);
		rig.Stub.Enqueue(TokenUrl, 200, TokenBody(Access, "REFRESH-SENTINEL"));

		// Act
		var result = await rig.Client.LoginAsync(Email, Password, TestContext.Current.CancellationToken);

		// Assert
		var connected = result.ShouldBeOfType<GarminLoginConnected>();
		connected.Tokens.AccessToken.ShouldBe(Access);
		connected.Tokens.RefreshToken.ShouldBe("REFRESH-SENTINEL");
		connected.Tokens.ClientId.ShouldBe(ClientId);
		connected.Tokens.AccessExpiresAt.ShouldBe(DateTimeOffset.FromUnixTimeSeconds(Exp));
		rig.Stub.Requests.Select(r => r.Endpoint).ShouldBe([LoginUrl, TokenUrl]);
		rig.Stub.Requests[1].Body.ShouldContain("service_ticket=ST-TICKET-SENTINEL");
		rig.Created.ShouldBe(1);
		rig.Stub.DisposeCount.ShouldBe(1);
	}

	[Fact]
	public async Task LoginShouldParkTheSessionWhenMfaIsRequiredAsync()
	{
		// Arrange
		using var rig = new Rig();
		rig.Stub.Enqueue(LoginUrl, 200, LoginMfa);

		// Act
		var result = await rig.Client.LoginAsync(Email, Password, TestContext.Current.CancellationToken);

		// Assert
		var pending = result.ShouldBeOfType<GarminLoginMfaRequired>();
		pending.ExpiresAt.ShouldBe(Now + GarminAuthClient.MfaChallengeLifetime);
		GarminAuthClient.MfaChallengeLifetime.ShouldBe(TimeSpan.FromMinutes(5));
		pending.ChallengeId.Length.ShouldBe(43);
		pending.ChallengeId.ShouldMatch("^[A-Za-z0-9_-]+$");
		rig.Stub.Requests.Count.ShouldBe(1);
		rig.Stub.DisposeCount.ShouldBe(0);
	}

	[Fact]
	public async Task LoginShouldDisposeTheSessionWhenParkingItFailsAsync()
	{
		// Arrange
		using var rig = new Rig();
		rig.Stub.Enqueue(LoginUrl, 200, LoginMfa);
		rig.Client.Dispose();

		// Act
		var act = async () => await rig.Client.LoginAsync(Email, Password, TestContext.Current.CancellationToken);

		// Assert
		await act.ShouldThrowAsync<ObjectDisposedException>();
		rig.Stub.DisposeCount.ShouldBe(1);
	}

	[Theory]
	[InlineData("invalid-credentials", GarminAuthFailure.InvalidCredentials)]
	[InlineData("http-429", GarminAuthFailure.RateLimited)]
	[InlineData("buried-429", GarminAuthFailure.RateLimited)]
	[InlineData("cloudflare", GarminAuthFailure.Blocked)]
	[InlineData("html-503", GarminAuthFailure.Outage)]
	[InlineData("cf-html-503", GarminAuthFailure.Blocked)]
	[InlineData("exchange-html-503", GarminAuthFailure.Outage)]
	[InlineData("exchange-cf-then-html-503", GarminAuthFailure.Blocked)]
	[InlineData("exchange-outage-then-json-400", GarminAuthFailure.Outage)]
	[InlineData("exchange-outage-then-transport", GarminAuthFailure.Outage)]
	[InlineData("transport", GarminAuthFailure.Unexpected)]
	[InlineData("invalid-client", GarminAuthFailure.Rejected)]
	[InlineData("no-refresh-token", GarminAuthFailure.Unexpected)]
	[InlineData("no-access-token", GarminAuthFailure.Unexpected)]
	public async Task LoginShouldMapEachFailureAsync(string scenario, GarminAuthFailure expected)
	{
		// Arrange
		using var rig = new Rig();
		switch (scenario)
		{
			case "invalid-credentials":
				rig.Stub.Enqueue(LoginUrl, 401, """{"responseStatus":{"type":"INVALID_USERNAME_PASSWORD"}}""");
				break;
			case "http-429":
				rig.Stub.Enqueue(LoginUrl, 429, """{"error":"rate limited"}""");
				break;
			case "buried-429":
				rig.Stub.Enqueue(LoginUrl, 200, """{"error":{"status-code":"429"}}""");
				break;
			case "cloudflare":
				rig.Stub.Enqueue(LoginUrl, 403, CloudflareHtml, "text/html");
				break;
			case "html-503":
				rig.Stub.Enqueue(LoginUrl, 503, TestHtml.ServiceUnavailableHtml, "text/html");
				break;
			case "cf-html-503":
				rig.Stub.Enqueue(LoginUrl, 503, TestHtml.ServiceUnavailableHtml, "text/html", ("cf-mitigated", "challenge"));
				break;
			case "exchange-html-503":
				rig.Stub.Enqueue(LoginUrl, 200, LoginOk);
				for (var i = 0; i < 4; i++)
				{
					rig.Stub.Enqueue(TokenUrl, 503, TestHtml.ServiceUnavailableHtml, "text/html");
				}

				break;
			case "exchange-cf-then-html-503":
				rig.Stub.Enqueue(LoginUrl, 200, LoginOk);
				rig.Stub.Enqueue(TokenUrl, 403, CloudflareHtml, "text/html", ("cf-mitigated", "challenge"));
				for (var i = 0; i < 3; i++)
				{
					rig.Stub.Enqueue(TokenUrl, 503, TestHtml.ServiceUnavailableHtml, "text/html");
				}

				break;
			case "exchange-outage-then-json-400":
				rig.Stub.Enqueue(LoginUrl, 200, LoginOk);
				rig.Stub.Enqueue(TokenUrl, 503, TestHtml.ServiceUnavailableHtml, "text/html");
				foreach (var _ in GarminEndpoints.DiClientIds.Skip(1))
				{
					rig.Stub.Enqueue(TokenUrl, 400, """{"error":"invalid_client"}""");
				}

				break;
			case "exchange-outage-then-transport":
				rig.Stub.Enqueue(LoginUrl, 200, LoginOk);
				for (var i = 0; i < 3; i++)
				{
					rig.Stub.Enqueue(TokenUrl, 503, TestHtml.ServiceUnavailableHtml, "text/html");
				}

				rig.Stub.EnqueueTransportFailure(TokenUrl);
				break;
			case "transport":
				rig.Stub.EnqueueTransportFailure(LoginUrl);
				break;
			case "invalid-client":
				rig.Stub.Enqueue(LoginUrl, 200, LoginOk);
				foreach (var _ in GarminEndpoints.DiClientIds)
				{
					rig.Stub.Enqueue(TokenUrl, 401, """{"error":"invalid_client"}""");
				}

				break;
			case "no-refresh-token":
				rig.Stub.Enqueue(LoginUrl, 200, LoginOk);
				rig.Stub.Enqueue(TokenUrl, 200, TokenBody(Access, null));
				break;
			default:
				rig.Stub.Enqueue(LoginUrl, 200, LoginOk);
				foreach (var _ in GarminEndpoints.DiClientIds)
				{
					rig.Stub.Enqueue(TokenUrl, 200, """{"refresh_token":"R"}""");
				}

				break;
		}

		// Act
		var result = await rig.Client.LoginAsync(Email, Password, TestContext.Current.CancellationToken);

		// Assert
		var failed = result.ShouldBeOfType<GarminLoginFailed>();
		failed.Failure.ShouldBe(expected);
		rig.Stub.DisposeCount.ShouldBe(1);
	}

	[Fact]
	public async Task VerifyMfaShouldResumeTheParkedSessionAsync()
	{
		// Arrange
		using var rig = new Rig();
		rig.Stub.Enqueue(LoginUrl, 200, LoginMfa);
		rig.Stub.Enqueue(VerifyUrl, 200, LoginOk);
		rig.Stub.Enqueue(TokenUrl, 200, TokenBody(Access, "REFRESH-SENTINEL"));
		var pending = (GarminLoginMfaRequired)await rig.Client.LoginAsync(Email, Password, TestContext.Current.CancellationToken);

		// Act
		var result = await rig.Client.VerifyMfaAsync(pending.ChallengeId, "123456", TestContext.Current.CancellationToken);

		// Assert
		result.ShouldBeOfType<GarminLoginConnected>().Tokens.RefreshToken.ShouldBe("REFRESH-SENTINEL");
		rig.Created.ShouldBe(1);
		rig.Stub.Requests.Select(r => r.Endpoint).ShouldBe([LoginUrl, VerifyUrl, TokenUrl]);
		var body = JsonNode.Parse(rig.Stub.Requests[1].Body)!.AsObject();
		body["mfaMethod"]!.GetValue<string>().ShouldBe("email");
		body["mfaVerificationCode"]!.GetValue<string>().ShouldBe("123456");
		rig.Stub.Requests[1].Body.ShouldNotContain(Password);
		rig.Stub.Requests[1].Body.ShouldNotContain(Email);
		rig.Stub.DisposeCount.ShouldBe(1);
	}

	[Fact]
	public async Task VerifyMfaShouldExpireAfterFiveMinutesWithoutARequestAsync()
	{
		// Arrange
		using var rig = new Rig();
		rig.Stub.Enqueue(LoginUrl, 200, LoginMfa);
		var pending = (GarminLoginMfaRequired)await rig.Client.LoginAsync(Email, Password, TestContext.Current.CancellationToken);
		rig.Time.Advance(GarminAuthClient.MfaChallengeLifetime);

		// Act
		var result = await rig.Client.VerifyMfaAsync(pending.ChallengeId, "123456", TestContext.Current.CancellationToken);

		// Assert
		result.ShouldBeOfType<GarminLoginFailed>().Failure.ShouldBe(GarminAuthFailure.MfaExpired);
		rig.Stub.Requests.Count.ShouldBe(1);
		rig.Stub.DisposeCount.ShouldBe(1);
	}

	[Fact]
	public async Task VerifyMfaShouldStillWorkOneSecondBeforeExpiryAsync()
	{
		// Arrange
		using var rig = new Rig();
		rig.Stub.Enqueue(LoginUrl, 200, LoginMfa);
		rig.Stub.Enqueue(VerifyUrl, 200, LoginOk);
		rig.Stub.Enqueue(TokenUrl, 200, TokenBody(Access, "R"));
		var pending = (GarminLoginMfaRequired)await rig.Client.LoginAsync(Email, Password, TestContext.Current.CancellationToken);
		rig.Time.Advance(GarminAuthClient.MfaChallengeLifetime - TimeSpan.FromSeconds(1));

		// Act
		var result = await rig.Client.VerifyMfaAsync(pending.ChallengeId, "123456", TestContext.Current.CancellationToken);

		// Assert
		result.ShouldBeOfType<GarminLoginConnected>();
	}

	[Fact]
	public async Task ParkingANewChallengeShouldDisposeAnExpiredOneAsync()
	{
		// Arrange
		using var first = new StubHandler();
		using var second = new StubHandler();
		first.Enqueue(LoginUrl, 200, LoginMfa);
		second.Enqueue(LoginUrl, 200, LoginMfa);
		var handlers = new Queue<StubHandler>([first, second]);
		var time = new FakeTimeProvider(Now);
		using var client = new GarminAuthClient(TestEndpoints.BaseUrls, () => handlers.Dequeue(), time);
		await client.LoginAsync(Email, Password, TestContext.Current.CancellationToken);
		time.Advance(GarminAuthClient.MfaChallengeLifetime);

		// Act
		await client.LoginAsync(Email, Password, TestContext.Current.CancellationToken);

		// Assert
		first.DisposeCount.ShouldBe(1);
		second.DisposeCount.ShouldBe(0);
	}

	[Fact]
	public async Task VerifyMfaShouldBeSingleUseAsync()
	{
		// Arrange
		using var rig = new Rig();
		rig.Stub.Enqueue(LoginUrl, 200, LoginMfa);
		rig.Stub.Enqueue(VerifyUrl, 401, """{"responseStatus":{"type":"INVALID_MFA_CODE"}}""");
		var pending = (GarminLoginMfaRequired)await rig.Client.LoginAsync(Email, Password, TestContext.Current.CancellationToken);

		// Act
		var wrong = await rig.Client.VerifyMfaAsync(pending.ChallengeId, "000000", TestContext.Current.CancellationToken);
		var again = await rig.Client.VerifyMfaAsync(pending.ChallengeId, "123456", TestContext.Current.CancellationToken);

		// Assert
		wrong.ShouldBeOfType<GarminLoginFailed>().Failure.ShouldBe(GarminAuthFailure.MfaRejected);
		again.ShouldBeOfType<GarminLoginFailed>().Failure.ShouldBe(GarminAuthFailure.MfaExpired);
		rig.Stub.Requests.Count.ShouldBe(2);
		rig.Stub.DisposeCount.ShouldBe(1);
	}

	[Fact]
	public async Task VerifyMfaWithAnUnknownChallengeShouldNotSendAnythingAsync()
	{
		// Arrange
		using var rig = new Rig();

		// Act
		var result = await rig.Client.VerifyMfaAsync("never-issued", "123456", TestContext.Current.CancellationToken);

		// Assert
		result.ShouldBeOfType<GarminLoginFailed>().Failure.ShouldBe(GarminAuthFailure.MfaExpired);
		rig.Created.ShouldBe(0);
		rig.Stub.Requests.ShouldBeEmpty();
	}

	[Theory]
	[InlineData("buried-429", GarminAuthFailure.RateLimited)]
	[InlineData("http-429", GarminAuthFailure.RateLimited)]
	[InlineData("cloudflare", GarminAuthFailure.Blocked)]
	[InlineData("html-503", GarminAuthFailure.Outage)]
	[InlineData("wrong-code", GarminAuthFailure.MfaRejected)]
	[InlineData("non-json", GarminAuthFailure.Unexpected)]
	[InlineData("transport", GarminAuthFailure.Unexpected)]
	[InlineData("no-ticket", GarminAuthFailure.Unexpected)]
	public async Task VerifyMfaShouldMapEachFailureAsync(string scenario, GarminAuthFailure expected)
	{
		// Arrange
		using var rig = new Rig();
		rig.Stub.Enqueue(LoginUrl, 200, LoginMfa);
		switch (scenario)
		{
			case "buried-429":
				rig.Stub.Enqueue(VerifyUrl, 401, """{"error":{"status-code":"429"}}""");
				break;
			case "http-429":
				rig.Stub.Enqueue(VerifyUrl, 429, """{"error":"rate limited"}""");
				break;
			case "cloudflare":
				rig.Stub.Enqueue(VerifyUrl, 403, CloudflareHtml, "text/html");
				break;
			case "html-503":
				rig.Stub.Enqueue(VerifyUrl, 503, TestHtml.ServiceUnavailableHtml, "text/html");
				break;
			case "wrong-code":
				rig.Stub.Enqueue(VerifyUrl, 401, """{"responseStatus":{"type":"INVALID_MFA_CODE"}}""");
				break;
			case "non-json":
				rig.Stub.Enqueue(VerifyUrl, 502, "bad gateway", "text/plain");
				break;
			case "transport":
				rig.Stub.EnqueueTransportFailure(VerifyUrl);
				break;
			default:
				rig.Stub.Enqueue(VerifyUrl, 200, """{"responseStatus":{"type":"SUCCESSFUL"}}""");
				break;
		}

		var pending = (GarminLoginMfaRequired)await rig.Client.LoginAsync(Email, Password, TestContext.Current.CancellationToken);

		// Act
		var result = await rig.Client.VerifyMfaAsync(pending.ChallengeId, "123456", TestContext.Current.CancellationToken);

		// Assert
		result.ShouldBeOfType<GarminLoginFailed>().Failure.ShouldBe(expected);
		rig.Stub.DisposeCount.ShouldBe(1);
	}

	[Fact]
	public async Task DisposeShouldDisposeEveryParkedHandlerAsync()
	{
		// Arrange
		using var first = new StubHandler();
		using var second = new StubHandler();
		first.Enqueue(LoginUrl, 200, LoginMfa);
		second.Enqueue(LoginUrl, 200, LoginMfa);
		var handlers = new Queue<StubHandler>([first, second]);
		var client = new GarminAuthClient(TestEndpoints.BaseUrls, () => handlers.Dequeue(), new FakeTimeProvider(Now));
		var one = (GarminLoginMfaRequired)await client.LoginAsync(Email, Password, TestContext.Current.CancellationToken);
		var two = (GarminLoginMfaRequired)await client.LoginAsync(Email, Password, TestContext.Current.CancellationToken);

		// Act
		client.Dispose();
		var afterOne = await client.VerifyMfaAsync(one.ChallengeId, "123456", TestContext.Current.CancellationToken);
		var afterTwo = await client.VerifyMfaAsync(two.ChallengeId, "123456", TestContext.Current.CancellationToken);

		// Assert
		first.DisposeCount.ShouldBe(1);
		second.DisposeCount.ShouldBe(1);
		afterOne.ShouldBeOfType<GarminLoginFailed>().Failure.ShouldBe(GarminAuthFailure.MfaExpired);
		afterTwo.ShouldBeOfType<GarminLoginFailed>().Failure.ShouldBe(GarminAuthFailure.MfaExpired);
		first.Requests.Count.ShouldBe(1);
		second.Requests.Count.ShouldBe(1);
	}

	[Fact]
	public async Task RefreshShouldReturnTheRotatedSetAsync()
	{
		// Arrange
		using var rig = new Rig();
		var fresh = Jwts.Make(ClientId, Now.ToUnixTimeSeconds(), Now.AddHours(25).ToUnixTimeSeconds());
		rig.Stub.Enqueue(TokenUrl, 200, TokenBody(fresh, "NEW-REFRESH-SENTINEL"));
		var old = new GarminTokenSet(Access, "OLD-REFRESH-SENTINEL", ClientId, Now);

		// Act
		var result = await rig.Client.RefreshAsync(old, TestContext.Current.CancellationToken);

		// Assert
		var refreshed = result.ShouldBeOfType<GarminRefreshRefreshed>();
		refreshed.Tokens.AccessToken.ShouldBe(fresh);
		refreshed.Tokens.RefreshToken.ShouldBe("NEW-REFRESH-SENTINEL");
		refreshed.Tokens.AccessExpiresAt.ShouldBe(Now.AddHours(25));
		var request = rig.Stub.Requests.ShouldHaveSingleItem();
		request.Body.ShouldContain("grant_type=refresh_token");
		request.Body.ShouldContain("refresh_token=OLD-REFRESH-SENTINEL");
		request.Body.ShouldContain("client_id=" + ClientId);
		rig.Stub.DisposeCount.ShouldBe(1);
	}

	[Fact]
	public async Task RefreshShouldKeepTheOldRefreshTokenWhenNoneComesBackAsync()
	{
		// Arrange
		using var rig = new Rig();
		rig.Stub.Enqueue(TokenUrl, 200, TokenBody(Access, null));

		// Act
		var result = await rig.Client.RefreshAsync(new GarminTokenSet("old", "OLD-REFRESH-SENTINEL", ClientId, Now), TestContext.Current.CancellationToken);

		// Assert
		result.ShouldBeOfType<GarminRefreshRefreshed>().Tokens.RefreshToken.ShouldBe("OLD-REFRESH-SENTINEL");
	}

	[Theory]
	[InlineData(400, """{"error":"invalid_grant"}""", "application/json")]
	[InlineData(401, """{"error":"invalid_client"}""", "application/json")]
	[InlineData(403, """{"error":"forbidden"}""", "application/json")]
	public async Task RefreshShouldBeRejectedOnInvalidGrantAndInvalidClientAsync(int status, string body, string contentType)
	{
		// Arrange
		using var rig = new Rig();
		rig.Stub.Enqueue(TokenUrl, status, body, contentType);

		// Act
		var result = await rig.Client.RefreshAsync(new GarminTokenSet("old", "OLD", ClientId, Now), TestContext.Current.CancellationToken);

		// Assert
		result.ShouldBeOfType<GarminRefreshRejected>().Diagnostics.Status.ShouldBe(status);
	}

	[Theory]
	[InlineData(403, "", "text/plain")]
	[InlineData(400, "Bad Request", "text/plain")]
	[InlineData(408, "", null)]
	public async Task RefreshShouldStayTransientOnANonJson4xxAsync(int status, string body, string? contentType)
	{
		// Arrange
		using var rig = new Rig();
		rig.Stub.Enqueue(TokenUrl, status, body, contentType);

		// Act
		var result = await rig.Client.RefreshAsync(new GarminTokenSet("old", "OLD", ClientId, Now), TestContext.Current.CancellationToken);

		// Assert
		var transient = result.ShouldBeOfType<GarminRefreshTransient>();
		transient.Failure.ShouldBe(GarminAuthFailure.Unexpected);
		transient.Diagnostics.Status.ShouldBe(status);
	}

	// passes-at-base: M4.34's IsRefusal already excludes 404; this pins the status part of it, so a widening to any JSON 4xx goes red.
	[Fact]
	public async Task RefreshShouldStayTransientOnAJson404Async()
	{
		// Arrange
		using var rig = new Rig();
		rig.Stub.Enqueue(TokenUrl, 404, """{"error":"not found"}""", "application/json");

		// Act
		var result = await rig.Client.RefreshAsync(new GarminTokenSet("old", "OLD", ClientId, Now), TestContext.Current.CancellationToken);

		// Assert
		var transient = result.ShouldBeOfType<GarminRefreshTransient>();
		transient.Failure.ShouldBe(GarminAuthFailure.Unexpected);
		transient.Diagnostics.Status.ShouldBe(404);
		transient.Diagnostics.Body.ShouldBe(BodyKind.Json);
	}

	[Theory]
	[InlineData("http-429", GarminAuthFailure.RateLimited)]
	[InlineData("cloudflare", GarminAuthFailure.Blocked)]
	[InlineData("html-503", GarminAuthFailure.Outage)]
	[InlineData("cf-html-503", GarminAuthFailure.Blocked)]
	[InlineData("cf-empty-html-503", GarminAuthFailure.Blocked)]
	[InlineData("http-500", GarminAuthFailure.Unexpected)]
	[InlineData("http-503", GarminAuthFailure.Unexpected)]
	[InlineData("transport", GarminAuthFailure.Unexpected)]
	[InlineData("no-access-token", GarminAuthFailure.Unexpected)]
	[InlineData("garbled", GarminAuthFailure.Unexpected)]
	public async Task RefreshShouldBeTransientOnThrottleBlockAndOutageAsync(string scenario, GarminAuthFailure expected)
	{
		// Arrange
		using var rig = new Rig();
		switch (scenario)
		{
			case "http-429":
				rig.Stub.Enqueue(TokenUrl, 429, """{"error":"rate limited"}""");
				break;
			case "cloudflare":
				rig.Stub.Enqueue(TokenUrl, 403, CloudflareHtml, "text/html");
				break;
			case "html-503":
				rig.Stub.Enqueue(TokenUrl, 503, TestHtml.ServiceUnavailableHtml, "text/html");
				break;
			case "cf-html-503":
				rig.Stub.Enqueue(TokenUrl, 503, TestHtml.ServiceUnavailableHtml, "text/html", ("cf-mitigated", "challenge"));
				break;
			case "cf-empty-html-503":
				rig.Stub.Enqueue(TokenUrl, 503, TestHtml.ServiceUnavailableHtml, "text/html", ("cf-mitigated", string.Empty));
				break;
			case "http-500":
				rig.Stub.Enqueue(TokenUrl, 500, """{"error":"server"}""");
				break;
			case "http-503":
				rig.Stub.Enqueue(TokenUrl, 503, "unavailable", "text/plain");
				break;
			case "transport":
				rig.Stub.EnqueueTransportFailure(TokenUrl);
				break;
			case "no-access-token":
				rig.Stub.Enqueue(TokenUrl, 200, """{"refresh_token":"R"}""");
				break;
			default:
				rig.Stub.Enqueue(TokenUrl, 200, "{not json", "application/json");
				break;
		}

		// Act
		var result = await rig.Client.RefreshAsync(new GarminTokenSet("old", "OLD", ClientId, Now), TestContext.Current.CancellationToken);

		// Assert
		result.ShouldBeOfType<GarminRefreshTransient>().Failure.ShouldBe(expected);
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	public async Task RefreshWithoutARefreshTokenShouldSendNothingAsync(string? refreshToken)
	{
		// Arrange
		using var rig = new Rig();

		// Act
		var result = await rig.Client.RefreshAsync(new GarminTokenSet("old", refreshToken, ClientId, Now), TestContext.Current.CancellationToken);

		// Assert
		result.ShouldBeOfType<GarminRefreshRejected>();
		rig.Created.ShouldBe(0);
		rig.Stub.Requests.ShouldBeEmpty();
	}

	[Fact]
	public async Task ResultsShouldNeverPrintSecretsAsync()
	{
		// Arrange: every secret flows over the wire first, so an absent sentinel proves something.
		using var rig = new Rig();
		var access = Jwts.Make(ClientId, Now.ToUnixTimeSeconds(), Exp);
		rig.Stub.Enqueue(LoginUrl, 200, LoginMfa);
		rig.Stub.Enqueue(VerifyUrl, 200, LoginOk);
		rig.Stub.Enqueue(TokenUrl, 200, TokenBody(access, "REFRESH-SENTINEL"));
		rig.Stub.Enqueue(TokenUrl, 200, TokenBody(access, "ROTATED-SENTINEL"));
		rig.Stub.Enqueue(LoginUrl, 401, """{"responseStatus":{"type":"INVALID_USERNAME_PASSWORD"}}""");

		// Act
		var pending = (GarminLoginMfaRequired)await rig.Client.LoginAsync(Email, Password, TestContext.Current.CancellationToken);
		var connected = await rig.Client.VerifyMfaAsync(pending.ChallengeId, "MFA-CODE-SENTINEL", TestContext.Current.CancellationToken);
		var tokens = ((GarminLoginConnected)connected).Tokens;
		var refreshed = await rig.Client.RefreshAsync(tokens, TestContext.Current.CancellationToken);
		var failed = await rig.Client.LoginAsync(Email, Password, TestContext.Current.CancellationToken);

		// Assert: the sentinels were sent.
		rig.Stub.Requests[0].Body.ShouldContain(Password);
		rig.Stub.Requests[1].Body.ShouldContain("MFA-CODE-SENTINEL");
		rig.Stub.Requests[2].Body.ShouldContain("ST-TICKET-SENTINEL");
		rig.Stub.Requests[3].Body.ShouldContain("refresh_token=REFRESH-SENTINEL");

		// Assert: and no result prints them.
		string[] results = [pending.ToString(), connected.ToString(), refreshed.ToString(), failed.ToString(), tokens.ToString()];
		string[] secrets = [Password, "MFA-CODE-SENTINEL", "ST-TICKET-SENTINEL", "REFRESH-SENTINEL", "ROTATED-SENTINEL", access, pending.ChallengeId, Email];
		foreach (var text in results)
		{
			foreach (var secret in secrets)
			{
				text.ShouldNotContain(secret);
			}
		}
	}

	private static string TokenBody(string access, string? refresh) => refresh is null
		? $$"""{"access_token":"{{access}}","expires_in":86400}"""
		: $$"""{"access_token":"{{access}}","refresh_token":"{{refresh}}","expires_in":86400}""";

	private sealed class Rig : IDisposable
	{
		public Rig()
		{
			Time = new FakeTimeProvider(Now);
			Client = new GarminAuthClient(TestEndpoints.BaseUrls, CreateHandler, Time);
		}

		public StubHandler Stub { get; } = new();

		public FakeTimeProvider Time { get; }

		public GarminAuthClient Client { get; }

		public int Created { get; private set; }

		public void Dispose()
		{
			Client.Dispose();
			Stub.Dispose();
		}

		private StubHandler CreateHandler()
		{
			Created++;
			return Stub;
		}
	}
}
