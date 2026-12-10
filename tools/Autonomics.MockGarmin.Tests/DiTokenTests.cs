using System.Globalization;
using System.Net;

using Shouldly;

using Xunit;

namespace Autonomics.MockGarmin.Tests;

public sealed class DiTokenTests
{
	[Fact]
	public async Task ExchangeShouldIssueAJwtAccessTokenAndAnOpaqueRefreshTokenAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateSsoClient();

		var reply = await client.LoginAndExchangeAsync();

		reply.Keys.ShouldBe(["access_token", "expires_in", "refresh_token", "token_type"]);
		reply.String("token_type").ShouldBe("bearer");
		reply.String("expires_in").ShouldBe("86400");
		reply.String("refresh_token")!.ShouldMatch("^mock-refresh-[0-9a-f]{32}$");
		var access = reply.String("access_token")!;
		AuthApi.Header(access).GetRawText().ShouldBe("""{"alg":"none","typ":"JWT"}""");
		var claims = AuthApi.Claims(access);
		claims.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal).ShouldBe(["client_id", "exp", "iat", "jti"]);
		claims.GetProperty("client_id").GetString().ShouldBe(AuthApi.ClientId);
		claims.GetProperty("iat").GetInt64().ShouldBe(factory.Time.GetUtcNow().ToUnixTimeSeconds());
		(claims.GetProperty("exp").GetInt64() - claims.GetProperty("iat").GetInt64()).ShouldBe(86400);
		(await client.GetStatusAsync(AuthApi.SocialProfile, access)).ShouldBe(HttpStatusCode.OK);
	}

	[Fact]
	public async Task ExchangeOfAnMfaTicketShouldAddTheMfaKeysAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateSsoClient();
		await client.PutAuthAsync(new { mfaRequired = true });
		await client.LoginAsync();
		var ticket = (await client.VerifyAsync("123456")).String("serviceTicketId")!;

		var reply = await client.ExchangeAsync(ticket);

		reply.Status.ShouldBe(HttpStatusCode.OK);
		reply.Keys.ShouldBe(["access_token", "expires_in", "mfa_expiration_timestamp", "mfa_expiration_timestamp_millis", "mfa_token", "refresh_token", "token_type"]);
		var expires = factory.Time.GetUtcNow().AddDays(30);
		reply.Json.GetProperty("mfa_expiration_timestamp_millis").GetInt64().ShouldBe(expires.ToUnixTimeMilliseconds());
		DateTimeOffset.Parse(reply.String("mfa_expiration_timestamp")!, CultureInfo.InvariantCulture).ShouldBe(expires);
		reply.String("mfa_token").ShouldNotBeNullOrEmpty();
	}

	[Fact]
	public async Task TokenEndpointShouldRejectAnUnsupportedGrantAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateSsoClient();
		var login = await client.LoginAsync();

		var reply = await client.ExchangeAsync(login.String("serviceTicketId")!, grant: "password");

		reply.Status.ShouldBe(HttpStatusCode.BadRequest);
		reply.Keys.ShouldBe(["error"]);
		reply.String("error").ShouldBe("unsupported_grant_type");
	}

	[Fact]
	public async Task TokenEndpointShouldRejectABadClientAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateSsoClient();
		var ticket = (await client.LoginAsync()).String("serviceTicketId")!;
		var form = new Dictionary<string, string> { ["client_id"] = AuthApi.ClientId, ["service_ticket"] = ticket, ["grant_type"] = AuthApi.GrantType, ["service_url"] = AuthApi.Service };

		var noBasic = await client.PostFormAsync(null, form);
		var mismatch = await client.ExchangeAsync(ticket, basicId: AuthApi.OldClientId);
		var unlisted = await client.ExchangeAsync(ticket, AuthApi.OldClientId);

		foreach (var reply in new[] { noBasic, mismatch, unlisted })
		{
			reply.Status.ShouldBe(HttpStatusCode.Unauthorized);
			reply.Keys.ShouldBe(["error"]);
			reply.String("error").ShouldBe("invalid_client");
		}

		(await client.ExchangeAsync(ticket)).Status.ShouldBe(HttpStatusCode.OK);
	}

	[Fact]
	public async Task ExchangeShouldRejectUnknownUsedAndMismatchedTicketsAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateSsoClient();
		var ticket = (await client.LoginAsync()).String("serviceTicketId")!;

		var unknown = await client.ExchangeAsync("ST-mock-unknown");
		var wrongService = await client.ExchangeAsync(ticket, service: "https://example.invalid/");
		var first = await client.ExchangeAsync(ticket);
		var reused = await client.ExchangeAsync(ticket);

		unknown.Status.ShouldBe(HttpStatusCode.BadRequest);
		unknown.Keys.ShouldBe(["error"]);
		unknown.String("error").ShouldBe("invalid_grant");
		wrongService.Status.ShouldBe(HttpStatusCode.BadRequest);
		wrongService.String("error").ShouldBe("invalid_grant");
		first.Status.ShouldBe(HttpStatusCode.OK);
		reused.Status.ShouldBe(HttpStatusCode.BadRequest);
		reused.String("error").ShouldBe("invalid_grant");
	}

	[Fact]
	public async Task RefreshShouldRotateTheRefreshTokenAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateSsoClient();
		var first = await client.LoginAndExchangeAsync();
		factory.Time.Advance(TimeSpan.FromMinutes(1));

		var second = await client.RefreshAsync(first.String("refresh_token")!);
		var reused = await client.RefreshAsync(first.String("refresh_token")!);
		var third = await client.RefreshAsync(second.String("refresh_token")!);

		second.Status.ShouldBe(HttpStatusCode.OK);
		second.Keys.ShouldBe(["access_token", "expires_in", "refresh_token", "token_type"]);
		second.String("refresh_token").ShouldNotBe(first.String("refresh_token"));
		second.String("access_token").ShouldNotBe(first.String("access_token"));
		reused.Status.ShouldBe(HttpStatusCode.BadRequest);
		reused.Keys.ShouldBe(["error"]);
		reused.String("error").ShouldBe("invalid_grant");
		third.Status.ShouldBe(HttpStatusCode.OK);
		(await client.GetStatusAsync(AuthApi.SocialProfile, second.String("access_token"))).ShouldBe(HttpStatusCode.OK);
		(await client.GetStatusAsync(AuthApi.SocialProfile, first.String("access_token"))).ShouldBe(HttpStatusCode.OK);
	}

	[Fact]
	public async Task RefreshShouldRejectAnUnknownTokenAndAnotherClientIdAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateSsoClient();
		await client.PutAuthAsync(new { diClientIds = new[] { AuthApi.ClientId, AuthApi.OldClientId } });
		var issued = await client.LoginAndExchangeAsync(AuthApi.OldClientId);

		var unknown = await client.RefreshAsync("mock-refresh-unknown");
		var otherClient = await client.RefreshAsync(issued.String("refresh_token")!, AuthApi.ClientId);
		var rightClient = await client.RefreshAsync(issued.String("refresh_token")!, AuthApi.OldClientId);

		unknown.Status.ShouldBe(HttpStatusCode.BadRequest);
		unknown.String("error").ShouldBe("invalid_grant");
		otherClient.Status.ShouldBe(HttpStatusCode.BadRequest);
		otherClient.String("error").ShouldBe("invalid_grant");
		rightClient.Status.ShouldBe(HttpStatusCode.OK);
		AuthApi.Claims(rightClient.String("access_token")!).GetProperty("client_id").GetString().ShouldBe(AuthApi.OldClientId);
	}

	[Fact]
	public async Task TokensShouldExpireWithTheClockAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateSsoClient();
		var issued = await client.LoginAndExchangeAsync();
		var access = issued.String("access_token")!;

		factory.Time.Advance(TimeSpan.FromSeconds(86399));
		(await client.GetStatusAsync(AuthApi.SocialProfile, access)).ShouldBe(HttpStatusCode.OK);
		factory.Time.Advance(TimeSpan.FromSeconds(1));
		(await client.GetStatusAsync(AuthApi.SocialProfile, access)).ShouldBe(HttpStatusCode.Unauthorized);

		factory.Time.Advance(TimeSpan.FromDays(30) - TimeSpan.FromDays(1) - TimeSpan.FromSeconds(1));
		var justInTime = await client.RefreshAsync(issued.String("refresh_token")!);
		justInTime.Status.ShouldBe(HttpStatusCode.OK);
		var rotated = justInTime.String("refresh_token")!;

		factory.Time.Advance(TimeSpan.FromDays(30));
		var expired = await client.RefreshAsync(rotated);
		expired.Status.ShouldBe(HttpStatusCode.BadRequest);
		expired.String("error").ShouldBe("invalid_grant");
	}

	[Fact]
	public async Task RevokingSessionsShouldKillIssuedTokensOnlyAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateSsoClient();
		var issued = await client.LoginAndExchangeAsync();
		(await client.GetStatusAsync(AuthApi.SocialProfile, issued.String("access_token"))).ShouldBe(HttpStatusCode.OK);

		using var revoked = await client.DeleteAsync(new Uri("/mock/auth/sessions", UriKind.Relative), TestContext.Current.CancellationToken);

		revoked.StatusCode.ShouldBe(HttpStatusCode.NoContent);
		(await client.GetStatusAsync(AuthApi.SocialProfile, issued.String("access_token"))).ShouldBe(HttpStatusCode.Unauthorized);
		(await client.GetStatusAsync(AuthApi.SocialProfile, MockGarminFactory.Token)).ShouldBe(HttpStatusCode.OK);
		var refreshed = await client.RefreshAsync(issued.String("refresh_token")!);
		refreshed.Status.ShouldBe(HttpStatusCode.BadRequest);
		refreshed.String("error").ShouldBe("invalid_grant");
	}

	[Fact]
	public async Task LifetimesShouldFollowTheAuthSettingsAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateSsoClient();
		(await client.PutAuthAsync(new { accessTokenLifetimeSeconds = 3600, refreshTokenLifetimeSeconds = 7200 })).Status.ShouldBe(HttpStatusCode.NoContent);

		var issued = await client.LoginAndExchangeAsync();

		issued.String("expires_in").ShouldBe("3600");
		var claims = AuthApi.Claims(issued.String("access_token")!);
		(claims.GetProperty("exp").GetInt64() - claims.GetProperty("iat").GetInt64()).ShouldBe(3600);
		factory.Time.Advance(TimeSpan.FromSeconds(7200));
		(await client.RefreshAsync(issued.String("refresh_token")!)).Status.ShouldBe(HttpStatusCode.BadRequest);
	}

	[Fact]
	public async Task DiClientIdsShouldComeFromConfigurationAsync()
	{
		await using var factory = new MockGarminFactory { Settings = new Dictionary<string, string> { ["MockGarmin:Auth:DiClientIds:0"] = AuthApi.OldClientId } };
		using var client = factory.CreateSsoClient();
		var ticket = (await client.LoginAsync()).String("serviceTicketId")!;

		(await client.ExchangeAsync(ticket)).Status.ShouldBe(HttpStatusCode.Unauthorized);
		(await client.ExchangeAsync(ticket, AuthApi.OldClientId)).Status.ShouldBe(HttpStatusCode.OK);
	}
}
