using System.Globalization;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;

namespace Autonomics.EndToEndTests.ReadModels;

/// <summary>
/// Every read model answers on the deployed app. Local and production hold different data, so these tests assert the
/// status and the presence of the top-level keys, never values.
/// </summary>
public sealed partial class ReadModelTests
{
	[Theory]
	[InlineData("api/settings", "throttle,runClassification,targets")]
	[InlineData("api/throttle", "date,condition,hrv,sleep,readiness,shortSleep")]
	[InlineData("api/wellness?from={from}&to={to}", "from,to,metrics,days")]
	[InlineData("api/summary?from={from}&to={to}", "from,to,days,daysWithData,vo2Max")]
	[InlineData("api/weekly?from={from}&to={to}", "from,to,weeks")]
	[InlineData("api/runs/comparisons?from={from}&to={to}", "from,to,totalRuns,groups")]
	[InlineData("api/strength?from={from}&to={to}", "from,to,sessions,routines")]
	[InlineData("api/auth/garmin/status", "status")]
	public async Task ObjectRouteShouldAnswerWithItsKeysAsync(string template, string keys)
	{
		ArgumentNullException.ThrowIfNull(template);
		using var client = E2EHttpClient.Create();
		var token = TestContext.Current.CancellationToken;

		using var response = await client.GetWithRetryAsync(Fill(template), token);

		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var body = await response.Content.ReadFromJsonAsync<JsonObject>(token);
		body.ShouldNotBeNull();
		ArgumentNullException.ThrowIfNull(keys);
		foreach (var key in keys.Split(','))
		{
			body.ContainsKey(key).ShouldBeTrue($"{template} has no top-level key '{key}'");
		}
	}

	[Theory]
	[InlineData("api/settings/hr-zones")]
	[InlineData("api/throttle/history?from={from}&to={to}")]
	[InlineData("api/sync/runs")]
	public async Task ListRouteShouldAnswerWithAnArrayAsync(string template)
	{
		ArgumentNullException.ThrowIfNull(template);
		using var client = E2EHttpClient.Create();
		var token = TestContext.Current.CancellationToken;

		using var response = await client.GetWithRetryAsync(Fill(template), token);

		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await response.Content.ReadFromJsonAsync<JsonArray>(token)).ShouldNotBeNull();
	}

	[Fact]
	public async Task BodyShouldAnswerWithJsonAsync()
	{
		using var client = E2EHttpClient.Create();
		var token = TestContext.Current.CancellationToken;

		using var response = await client.GetWithRetryAsync(Fill("api/body?from={from}&to={to}"), token);

		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await response.Content.ReadFromJsonAsync<JsonNode>(token)).ShouldNotBeNull();
	}

	[Theory]
	[InlineData("api/throttle/history")]
	[InlineData("api/wellness")]
	[InlineData("api/summary")]
	[InlineData("api/weekly")]
	[InlineData("api/runs/comparisons")]
	[InlineData("api/strength")]
	[InlineData("api/body")]
	public async Task RangeRouteShouldRejectFromAfterToAsync(string path)
	{
		ArgumentNullException.ThrowIfNull(path);
		using var client = E2EHttpClient.Create();
		var token = TestContext.Current.CancellationToken;

		using var response = await client.GetWithRetryAsync($"{path}?from=2026-02-01&to=2026-01-01", token);

		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
	}

	[Fact]
	public async Task SpaShouldBeRevalidatedAndItsHashedAssetsShouldBeImmutableAsync()
	{
		using var client = E2EHttpClient.Create();
		var token = TestContext.Current.CancellationToken;

		using var shell = await client.GetWithRetryAsync(string.Empty, token);
		shell.StatusCode.ShouldBe(HttpStatusCode.OK);
		shell.Headers.CacheControl.ShouldNotBeNull();
		shell.Headers.CacheControl.NoCache.ShouldBeTrue();
		var html = await shell.Content.ReadAsStringAsync(token);

		var asset = AssetPath().Match(html);
		asset.Success.ShouldBeTrue("the SPA shell references no hashed asset under /autonomics/assets/");
		using var response = await client.GetWithRetryAsync(asset.Groups[1].Value, token);
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		CacheControlOf(response.Headers).ShouldContain("immutable");
	}

	private static string CacheControlOf(HttpResponseHeaders headers) => headers.CacheControl?.ToString() ?? string.Empty;

	/// <summary>Fills <c>{from}</c> and <c>{to}</c> with the last 28 days; a relative window keeps the test free of data assumptions.</summary>
	private static string Fill(string template)
	{
		var today = DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime);
		return template
			.Replace("{from}", today.AddDays(-28).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), StringComparison.Ordinal)
			.Replace("{to}", today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), StringComparison.Ordinal);
	}

	[GeneratedRegex("/autonomics/(assets/[^\"']+)")]
	private static partial Regex AssetPath();
}
