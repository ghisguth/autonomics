using System.Net;

using Autonomics.Garmin.Auth;

using Shouldly;

using Xunit;

namespace Autonomics.MockGarmin.Tests;

/// <summary>The M2.1 probe's own protocol classes, pointed at the mock through the factory's in-memory client (the probe's absolute Garmin URIs are served by the test server, no socket is opened).</summary>
public sealed class ProbeParityTests
{
	private const string Email = "dev@example.com";
	private const string Password = "mock-password";

	private static readonly GarminEndpoints Endpoints = new(new GarminBaseUrls { Sso = new Uri("https://sso.mock.example"), DiAuth = new Uri("https://diauth.mock.example"), ConnectApi = new Uri("https://connectapi.mock.example") });

	[Fact]
	public async Task PlainLoginExchangeApiGetAndRefreshShouldSucceedAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateSsoClient();
		var login = await new MobileSsoLogin(client, Endpoints, factory.Time).LoginAsync(Email, Password, TestContext.Current.CancellationToken);

		login.Step.Outcome.ShouldBe(StepOutcome.Success);
		var exchange = await new DiTokenClient(client, Endpoints, factory.Time).ExchangeAsync(login.Ticket!, TestContext.Current.CancellationToken);

		exchange.Step.Outcome.ShouldBe(StepOutcome.Success);
		exchange.Tried.ShouldBe(1);
		exchange.ClientId.ShouldBe(AuthApi.ClientId);
		exchange.NewRefresh.ShouldBeTrue();
		exchange.AccessLifetime.ShouldBe("86400");
		exchange.RefreshLifetime.ShouldBe("opaque");
		var check = new ConnectCheck(client, Endpoints, factory.Time);
		(await check.GetSocialProfileAsync(exchange.Tokens!, TestContext.Current.CancellationToken)).Outcome.ShouldBe(StepOutcome.Success);

		var refreshed = await new DiTokenClient(client, Endpoints, factory.Time).RefreshAsync(exchange.Tokens!, TestContext.Current.CancellationToken);

		refreshed.Step.Outcome.ShouldBe(StepOutcome.Success);
		refreshed.NewRefresh.ShouldBeTrue();
		refreshed.Tokens!.RefreshToken.ShouldNotBe(exchange.Tokens!.RefreshToken);
		(await check.GetSocialProfileAsync(refreshed.Tokens, TestContext.Current.CancellationToken)).Outcome.ShouldBe(StepOutcome.Success);
	}

	[Fact]
	public async Task MfaLoginShouldVerifyAndExchangeWithTheMfaKeysAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateSsoClient();
		await client.PutAuthAsync(new { mfaRequired = true });
		var sso = new MobileSsoLogin(client, Endpoints, factory.Time);

		var login = await sso.LoginAsync(Email, Password, TestContext.Current.CancellationToken);
		var verified = await sso.VerifyMfaAsync(login.MfaMethod!, "123456", TestContext.Current.CancellationToken);
		var exchange = await new DiTokenClient(client, Endpoints, factory.Time).ExchangeAsync(verified.Ticket!, TestContext.Current.CancellationToken);

		login.Step.Outcome.ShouldBe(StepOutcome.MfaRequired);
		login.MfaMethod.ShouldBe("email");
		verified.Step.Outcome.ShouldBe(StepOutcome.Success);
		exchange.Step.Outcome.ShouldBe(StepOutcome.Success);
		exchange.Keys.ShouldContain("mfa_token");
		exchange.Keys.ShouldContain("mfa_expiration_timestamp");
		exchange.Keys.ShouldContain("mfa_expiration_timestamp_millis");
	}

	[Fact]
	public async Task WrongPasswordShouldBeInvalidCredentialsAndAWrongMfaCodeUnexpectedAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateSsoClient();
		await client.PutAuthAsync(new { mfaRequired = true });
		var sso = new MobileSsoLogin(client, Endpoints, factory.Time);

		var bad = await sso.LoginAsync(Email, "wrong", TestContext.Current.CancellationToken);
		await sso.LoginAsync(Email, Password, TestContext.Current.CancellationToken);
		var wrongCode = await sso.VerifyMfaAsync("email", "000000", TestContext.Current.CancellationToken);

		bad.Step.Outcome.ShouldBe(StepOutcome.InvalidCredentials);

		// The probe has no wrong-code outcome (INVALID_MFA_CODE is invented): pinned, not fixed.
		wrongCode.Step.Outcome.ShouldBe(StepOutcome.Unexpected);
	}

	[Theory]
	[InlineData("""{"pathPrefix":"/mobile/api/login","status":429}""", StepOutcome.RateLimited)]
	[InlineData("""{"pathPrefix":"/mobile/api/login","body":"error-429"}""", StepOutcome.RateLimited)]
	[InlineData("""{"pathPrefix":"/mobile/api/login","body":"cloudflare"}""", StepOutcome.Blocked)]
	public async Task ScriptedLoginFailuresShouldBeClassifiedAsInTheProbeAsync(string scenario, StepOutcome expected)
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateSsoClient();
		using var content = new StringContent(scenario, System.Text.Encoding.UTF8, "application/json");
		using var posted = await client.PostAsync(new Uri("/mock/scenarios", UriKind.Relative), content, TestContext.Current.CancellationToken);
		posted.StatusCode.ShouldBe(HttpStatusCode.NoContent);

		var login = await new MobileSsoLogin(client, Endpoints, factory.Time).LoginAsync(Email, Password, TestContext.Current.CancellationToken);

		login.Step.Outcome.ShouldBe(expected);
	}

	[Fact]
	public async Task ExchangeShouldTryTheNextClientIdWhenTheFirstIsNotAcceptedAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateSsoClient();
		await client.PutAuthAsync(new { diClientIds = new[] { AuthApi.OldClientId } });
		var login = await new MobileSsoLogin(client, Endpoints, factory.Time).LoginAsync(Email, Password, TestContext.Current.CancellationToken);

		var exchange = await new DiTokenClient(client, Endpoints, factory.Time).ExchangeAsync(login.Ticket!, TestContext.Current.CancellationToken);

		exchange.Step.Outcome.ShouldBe(StepOutcome.Success);
		exchange.Tried.ShouldBe(2);
		exchange.ClientId.ShouldBe(AuthApi.OldClientId);
	}

	[Fact]
	public async Task RefreshWithAUsedTokenShouldBeRejectedAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateSsoClient();
		var login = await new MobileSsoLogin(client, Endpoints, factory.Time).LoginAsync(Email, Password, TestContext.Current.CancellationToken);
		var di = new DiTokenClient(client, Endpoints, factory.Time);
		var exchange = await di.ExchangeAsync(login.Ticket!, TestContext.Current.CancellationToken);
		(await di.RefreshAsync(exchange.Tokens!, TestContext.Current.CancellationToken)).Step.Outcome.ShouldBe(StepOutcome.Success);

		var reused = await di.RefreshAsync(exchange.Tokens!, TestContext.Current.CancellationToken);

		reused.Step.Outcome.ShouldBe(StepOutcome.Rejected);
		reused.Step.Status.ShouldBe(400);
	}
}
