using System.Net;
using System.Net.Http.Headers;

using Shouldly;

using Xunit;

namespace Autonomics.MockGarmin.Tests;

public sealed class AuthAndScenarioTests
{
	private const string Summary = "/usersummary-service/usersummary/daily/u?calendarDate=2026-12-06";

	[Fact]
	public async Task MissingOrUnknownTokenShouldBeUnauthorizedAsync()
	{
		await using var factory = new MockGarminFactory();
		using var anonymous = factory.CreateClient();
		using var wrong = factory.CreateAuthorizedClient("other-token");
		using var basic = factory.CreateClient();
		basic.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", MockGarminFactory.Token);

		foreach (var client in new[] { anonymous, wrong, basic })
		{
			(await GetAsync(client, Summary)).ShouldBe(HttpStatusCode.Unauthorized);
		}

		(await GetAsync(anonymous, "/usersummary-service/usersummary/daily/2026-12-06")).ShouldBe(HttpStatusCode.Unauthorized);
		(await GetAsync(anonymous, "/unknown/path")).ShouldBe(HttpStatusCode.Unauthorized);
		(await GetAsync(anonymous, "/health")).ShouldBe(HttpStatusCode.OK);
	}

	[Fact]
	public async Task SeededTokenShouldBeAcceptedAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateAuthorizedClient();

		(await GetAsync(client, Summary)).ShouldBe(HttpStatusCode.OK);
	}

	[Fact]
	public async Task TokenPostedWithAnExpiryShouldExpireAsync()
	{
		await using var factory = new MockGarminFactory();
		using var admin = factory.CreateClient();
		using var client = factory.CreateAuthorizedClient("short-lived");
		var expiresAt = factory.Time.GetUtcNow().AddMinutes(10);

		using var created = await admin.PostAsJsonAsync(new Uri("/mock/tokens", UriKind.Relative), new { accessToken = "short-lived", expiresAt }, TestContext.Current.CancellationToken);
		created.IsSuccessStatusCode.ShouldBeTrue();
		(await GetAsync(client, Summary)).ShouldBe(HttpStatusCode.OK);

		factory.Time.Advance(TimeSpan.FromMinutes(9));
		(await GetAsync(client, Summary)).ShouldBe(HttpStatusCode.OK);

		factory.Time.Advance(TimeSpan.FromMinutes(1));
		(await GetAsync(client, Summary)).ShouldBe(HttpStatusCode.Unauthorized);
	}

	[Fact]
	public async Task RevokedTokenShouldBeUnauthorizedAsync()
	{
		await using var factory = new MockGarminFactory();
		using var admin = factory.CreateClient();
		using var client = factory.CreateAuthorizedClient("second");
		using var created = await admin.PostAsJsonAsync(new Uri("/mock/tokens", UriKind.Relative), new { accessToken = "second" }, TestContext.Current.CancellationToken);
		created.IsSuccessStatusCode.ShouldBeTrue();
		(await GetAsync(client, Summary)).ShouldBe(HttpStatusCode.OK);

		using var revoked = await admin.DeleteAsync(new Uri("/mock/tokens/second", UriKind.Relative), TestContext.Current.CancellationToken);

		revoked.IsSuccessStatusCode.ShouldBeTrue();
		(await GetAsync(client, Summary)).ShouldBe(HttpStatusCode.Unauthorized);
	}

	[Fact]
	public async Task SeededTokenShouldBeRevocableAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateAuthorizedClient();

		using var revoked = await client.DeleteAsync(new Uri("/mock/tokens/" + MockGarminFactory.Token, UriKind.Relative), TestContext.Current.CancellationToken);

		revoked.IsSuccessStatusCode.ShouldBeTrue();
		(await GetAsync(client, Summary)).ShouldBe(HttpStatusCode.Unauthorized);
	}

	[Fact]
	public async Task ScenarioShouldAnswer429WithRetryAfterOnceAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateAuthorizedClient();
		await PostScenarioAsync(client, new { pathPrefix = "/usersummary-service", status = 429, retryAfterSeconds = 30 });

		using var limited = await client.GetAsync(new Uri(Summary, UriKind.Relative), TestContext.Current.CancellationToken);

		limited.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
		limited.Headers.RetryAfter!.Delta.ShouldBe(TimeSpan.FromSeconds(30));
		(await GetAsync(client, Summary)).ShouldBe(HttpStatusCode.OK);
	}

	[Fact]
	public async Task ScenarioShouldAnswer503TwiceAndOnlyForItsPrefixAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateAuthorizedClient();
		await PostScenarioAsync(client, new { pathPrefix = "/usersummary-service", status = 503, times = 2 });

		(await GetAsync(client, "/hrv-service/hrv/2026-12-06")).ShouldBe(HttpStatusCode.OK);
		(await GetAsync(client, Summary)).ShouldBe(HttpStatusCode.ServiceUnavailable);
		(await GetAsync(client, Summary)).ShouldBe(HttpStatusCode.ServiceUnavailable);
		(await GetAsync(client, Summary)).ShouldBe(HttpStatusCode.OK);
	}

	[Fact]
	public async Task ScenarioShouldFireBeforeTheTokenCheckAsync()
	{
		await using var factory = new MockGarminFactory();
		using var anonymous = factory.CreateClient();
		await PostScenarioAsync(anonymous, new { pathPrefix = "/usersummary-service", status = 500 });

		(await GetAsync(anonymous, Summary)).ShouldBe(HttpStatusCode.InternalServerError);
		(await GetAsync(anonymous, Summary)).ShouldBe(HttpStatusCode.Unauthorized);
	}

	[Fact]
	public async Task RootScenarioShouldNeverInterceptHealthOrAdminRoutesAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateAuthorizedClient();
		await PostScenarioAsync(client, new { pathPrefix = "/", status = 503, times = 5 });

		(await GetAsync(client, "/health")).ShouldBe(HttpStatusCode.OK);
		(await GetAsync(client, Summary)).ShouldBe(HttpStatusCode.ServiceUnavailable);
		using var cleared = await client.DeleteAsync(new Uri("/mock/scenarios", UriKind.Relative), TestContext.Current.CancellationToken);
		cleared.IsSuccessStatusCode.ShouldBeTrue();
		(await GetAsync(client, Summary)).ShouldBe(HttpStatusCode.OK);
	}

	[Theory]
	[InlineData(99)]
	[InlineData(600)]
	public async Task ScenarioShouldRejectAnInvalidStatusAsync(int status)
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateClient();

		using var response = await client.PostAsJsonAsync(new Uri("/mock/scenarios", UriKind.Relative), new { pathPrefix = "/x", status }, TestContext.Current.CancellationToken);

		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
	}

	private static async Task PostScenarioAsync(HttpClient client, object scenario)
	{
		using var response = await client.PostAsJsonAsync(new Uri("/mock/scenarios", UriKind.Relative), scenario, TestContext.Current.CancellationToken);
		response.IsSuccessStatusCode.ShouldBeTrue();
	}

	private static async Task<HttpStatusCode> GetAsync(HttpClient client, string url)
	{
		using var response = await client.GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);
		return response.StatusCode;
	}
}
