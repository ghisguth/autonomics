using System.Net;

using Shouldly;

using Xunit;

namespace Autonomics.MockGarmin.Tests;

public sealed class ScenarioBodyTests
{
	private const string Login = "/mobile/api/login";

	[Fact]
	public async Task LoginShouldAnswer429WithRetryAfterOnceAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateSsoClient();
		(await client.PostJsonAsync("/mock/scenarios", new { pathPrefix = Login, status = 429, retryAfterSeconds = 60 })).Status.ShouldBe(HttpStatusCode.NoContent);

		var limited = await client.LoginAsync();
		var normal = await client.LoginAsync();

		limited.Status.ShouldBe(HttpStatusCode.TooManyRequests);
		limited.Headers.RetryAfter!.Delta.ShouldBe(TimeSpan.FromSeconds(60));
		normal.Status.ShouldBe(HttpStatusCode.OK);
	}

	[Fact]
	public async Task CloudflareBodyShouldAnswerAnHtmlChallengeAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateSsoClient();
		await client.PostJsonAsync("/mock/scenarios", new { pathPrefix = Login, body = "cloudflare" });

		var blocked = await client.LoginAsync();
		var normal = await client.LoginAsync();

		blocked.Status.ShouldBe(HttpStatusCode.Forbidden);
		blocked.Text.ShouldContain("<title>Just a moment...</title>");
		blocked.Headers.GetValues("server").ShouldBe(["cloudflare"]);
		blocked.Headers.GetValues("cf-mitigated").ShouldBe(["challenge"]);
		normal.Status.ShouldBe(HttpStatusCode.OK);
	}

	[Fact]
	public async Task CloudflareBodyShouldServeTextHtmlAndHonourAnExplicitStatusAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateClient();
		await client.PostJsonAsync("/mock/scenarios", new { pathPrefix = Login, body = "cloudflare", status = 503 });

		using var content = new StringContent("{}");
		using var response = await client.PostAsync(new Uri(AuthApi.LoginUrl, UriKind.Relative), content, TestContext.Current.CancellationToken);

		response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
		response.Content.Headers.ContentType!.MediaType.ShouldBe("text/html");
	}

	[Fact]
	public async Task Error429BodyShouldAnswer200WithABuriedStatusCodeAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateSsoClient();
		await client.PostJsonAsync("/mock/scenarios", new { pathPrefix = Login, body = "error-429" });

		var buried = await client.LoginAsync();

		buried.Status.ShouldBe(HttpStatusCode.OK);
		buried.Keys.ShouldBe(["error"]);
		buried.String("error", "status-code").ShouldBe("429");
		(await client.LoginAsync()).String("responseStatus", "type").ShouldBe("SUCCESSFUL");
	}

	[Fact]
	public async Task ScenarioShouldNeedAStatusOrAKnownBodyAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateClient();

		(await client.PostJsonAsync("/mock/scenarios", new { pathPrefix = Login, body = "cloudflare" })).Status.ShouldBe(HttpStatusCode.NoContent);
		(await client.PostJsonAsync("/mock/scenarios", new { pathPrefix = Login })).Status.ShouldBe(HttpStatusCode.BadRequest);
		(await client.PostJsonAsync("/mock/scenarios", new { pathPrefix = Login, body = "nonsense" })).Status.ShouldBe(HttpStatusCode.BadRequest);
		(await client.PostJsonAsync("/mock/scenarios", new { pathPrefix = Login, body = "error-429", status = 700 })).Status.ShouldBe(HttpStatusCode.BadRequest);
	}

	[Fact]
	public async Task AuthSettingsShouldBePartiallyUpdatableAndValidatedAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateSsoClient();

		(await client.PutAuthAsync(new { password = "changed" })).Status.ShouldBe(HttpStatusCode.NoContent);

		(await client.LoginAsync()).Status.ShouldBe(HttpStatusCode.Unauthorized);
		(await client.LoginAsync(password: "changed")).Status.ShouldBe(HttpStatusCode.OK);
		(await client.PutAuthAsync(new { accessTokenLifetimeSeconds = 0 })).Status.ShouldBe(HttpStatusCode.BadRequest);
		(await client.PutAuthAsync(new { refreshTokenLifetimeSeconds = -1 })).Status.ShouldBe(HttpStatusCode.BadRequest);
		(await client.PutAuthAsync(new { diClientIds = Array.Empty<string>() })).Status.ShouldBe(HttpStatusCode.BadRequest);
		(await client.LoginAsync(password: "changed")).Status.ShouldBe(HttpStatusCode.OK);
	}
}
