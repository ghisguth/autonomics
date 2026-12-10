using Autonomics.Garmin.Auth;
using Autonomics.Testing;

using Microsoft.Extensions.Time.Testing;

using Shouldly;

using Xunit;

namespace Autonomics.Garmin.Tests;

public sealed class DiTokenExpiryTests
{
	private const string TokenUrl = "https://diauth.mock.example/di-oauth2-service/oauth/token";
	private const string ClientId = "GARMIN_CONNECT_MOBILE_ANDROID_DI_2025Q2";

	private static readonly DateTimeOffset Now = new(2026, 12, 8, 8, 0, 0, TimeSpan.Zero);

	[Fact]
	public async Task AccessExpiryShouldFallBackToExpiresInThenNowAsync()
	{
		// Arrange: a JWT with exp, an opaque token with expires_in, an opaque token with neither.
		var jwt = Jwts.Make(ClientId, 1000, 1000 + 3600);
		using var stub = new StubHandler();
		stub.Enqueue(TokenUrl, 200, $"{{\"access_token\":\"{jwt}\",\"refresh_token\":\"R1\",\"expires_in\":99999}}")
			.Enqueue(TokenUrl, 200, "{\"access_token\":\"opaque-1\",\"refresh_token\":\"R2\",\"expires_in\":7200}")
			.Enqueue(TokenUrl, 200, "{\"access_token\":\"opaque-2\",\"refresh_token\":\"R3\"}");
		using var client = new HttpClient(stub);
		var di = new DiTokenClient(client, TestEndpoints.Default, new FakeTimeProvider(Now));

		// Act
		var fromJwt = await di.ExchangeAsync("ST", TestContext.Current.CancellationToken);
		var fromExpiresIn = await di.ExchangeAsync("ST", TestContext.Current.CancellationToken);
		var fromNow = await di.ExchangeAsync("ST", TestContext.Current.CancellationToken);

		// Assert
		fromJwt.Tokens!.AccessExpiresAt.ShouldBe(DateTimeOffset.FromUnixTimeSeconds(4600));
		fromExpiresIn.Tokens!.AccessExpiresAt.ShouldBe(Now.AddSeconds(7200));
		fromNow.Tokens!.AccessExpiresAt.ShouldBe(Now);
		fromNow.Tokens.NeedsRefresh(Now).ShouldBeTrue();
	}

	[Fact]
	public async Task RefreshShouldComputeTheExpiryOfTheNewAccessTokenAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(TokenUrl, 200, "{\"access_token\":\"opaque-3\",\"expires_in\":600}");
		using var client = new HttpClient(stub);
		var di = new DiTokenClient(client, TestEndpoints.Default, new FakeTimeProvider(Now));

		// Act
		var reply = await di.RefreshAsync(new GarminTokenSet("old", "OLD-R", ClientId, Now), TestContext.Current.CancellationToken);

		// Assert
		reply.Tokens!.AccessExpiresAt.ShouldBe(Now.AddSeconds(600));
		reply.Tokens.RefreshToken.ShouldBe("OLD-R");
	}
}
