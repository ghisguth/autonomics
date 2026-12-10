using System.Net;

using Autonomics.Garmin.Auth;

using Shouldly;

using Xunit;

namespace Autonomics.Garmin.Tests;

/// <summary>The production auth client against MockGarmin's SSO and DI routes (in memory, no socket).</summary>
public sealed class GarminAuthClientMockGarminTests
{
	private const string Email = "dev@example.com";
	private const string Password = "mock-password";

	[Fact]
	public async Task PlainLoginShouldConnectAndTheAccessTokenShouldPassTheConnectCheckAsync()
	{
		// Arrange
		await using var factory = new MockGarminAuthFactory();
		using var client = factory.CreateAuthClient();

		// Act
		var result = await client.LoginAsync(Email, Password, TestContext.Current.CancellationToken);

		// Assert
		var tokens = result.ShouldBeOfType<GarminLoginResult.Connected>().Tokens;
		tokens.RefreshToken.ShouldNotBeNullOrEmpty();
		tokens.AccessExpiresAt.ShouldBe(factory.Time.GetUtcNow().AddHours(24));
		tokens.NeedsRefresh(factory.Time.GetUtcNow()).ShouldBeFalse();
		using var http = factory.CreateClient();
		var check = await new ConnectCheck(http, new GarminEndpoints(factory.BaseUrls()), factory.Time).GetSocialProfileAsync(tokens, TestContext.Current.CancellationToken);
		check.Outcome.ShouldBe(StepOutcome.Success);
	}

	[Fact]
	public async Task MfaLoginShouldBeParkedVerifiedOnceAndConnectAsync()
	{
		// Arrange
		await using var factory = new MockGarminAuthFactory();
		await SetAuthAsync(factory, new { mfaRequired = true });
		using var client = factory.CreateAuthClient();

		// Act
		var pending = await client.LoginAsync(Email, Password, TestContext.Current.CancellationToken);
		var challenge = pending.ShouldBeOfType<GarminLoginResult.MfaRequired>();
		var verified = await client.VerifyMfaAsync(challenge.ChallengeId, "123456", TestContext.Current.CancellationToken);
		var again = await client.VerifyMfaAsync(challenge.ChallengeId, "123456", TestContext.Current.CancellationToken);

		// Assert
		verified.ShouldBeOfType<GarminLoginResult.Connected>().Tokens.RefreshToken.ShouldNotBeNullOrEmpty();
		again.ShouldBeOfType<GarminLoginResult.Failed>().Failure.ShouldBe(GarminAuthFailure.MfaExpired);
	}

	[Fact]
	public async Task RefreshShouldRotateTheTokensAndRejectTheUsedOneAsync()
	{
		// Arrange
		await using var factory = new MockGarminAuthFactory();
		using var client = factory.CreateAuthClient();
		var first = ((GarminLoginResult.Connected)await client.LoginAsync(Email, Password, TestContext.Current.CancellationToken)).Tokens;

		// Act
		var rotated = await client.RefreshAsync(first, TestContext.Current.CancellationToken);
		var reused = await client.RefreshAsync(first, TestContext.Current.CancellationToken);
		var second = rotated.ShouldBeOfType<GarminRefreshResult.Refreshed>().Tokens;
		var next = await client.RefreshAsync(second, TestContext.Current.CancellationToken);

		// Assert
		second.RefreshToken.ShouldNotBe(first.RefreshToken);
		second.AccessToken.ShouldNotBe(first.AccessToken);
		reused.ShouldBeOfType<GarminRefreshResult.Rejected>().Diagnostics.Status.ShouldBe(400);
		next.ShouldBeOfType<GarminRefreshResult.Refreshed>();
	}

	[Fact]
	public async Task WrongPasswordAndWrongCodeShouldBeMappedAsync()
	{
		// Arrange
		await using var factory = new MockGarminAuthFactory();
		await SetAuthAsync(factory, new { mfaRequired = true });
		using var client = factory.CreateAuthClient();

		// Act
		var wrongPassword = await client.LoginAsync(Email, "wrong-password", TestContext.Current.CancellationToken);
		var pending = (GarminLoginResult.MfaRequired)await client.LoginAsync(Email, Password, TestContext.Current.CancellationToken);
		var wrongCode = await client.VerifyMfaAsync(pending.ChallengeId, "000000", TestContext.Current.CancellationToken);

		// Assert
		wrongPassword.ShouldBeOfType<GarminLoginResult.Failed>().Failure.ShouldBe(GarminAuthFailure.InvalidCredentials);
		wrongCode.ShouldBeOfType<GarminLoginResult.Failed>().Failure.ShouldBe(GarminAuthFailure.MfaRejected);
	}

	[Fact]
	public async Task AThrottledLoginShouldBeRateLimitedAsync()
	{
		// Arrange
		await using var factory = new MockGarminAuthFactory();
		using var admin = factory.CreateClient();
		using var scenario = JsonContent.Create(new { pathPrefix = "/mobile/api/login", status = 429 });
		using var posted = await admin.PostAsync(new Uri("/mock/scenarios", UriKind.Relative), scenario, TestContext.Current.CancellationToken);
		posted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
		using var client = factory.CreateAuthClient();

		// Act
		var result = await client.LoginAsync(Email, Password, TestContext.Current.CancellationToken);

		// Assert
		result.ShouldBeOfType<GarminLoginResult.Failed>().Failure.ShouldBe(GarminAuthFailure.RateLimited);
	}

	private static async Task SetAuthAsync(MockGarminAuthFactory factory, object patch)
	{
		using var admin = factory.CreateClient();
		using var response = await admin.PutAsJsonAsync(new Uri("/mock/auth", UriKind.Relative), patch, TestContext.Current.CancellationToken);
		response.EnsureSuccessStatusCode();
	}
}
