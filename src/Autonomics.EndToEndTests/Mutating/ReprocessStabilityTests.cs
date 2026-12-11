namespace Autonomics.EndToEndTests.Mutating;

/// <summary>
/// Local only: reprocessing rewrites projections (and <c>projected_at</c>), so it never runs on production, where this
/// suite runs after every deploy. One fixed past week, older than the 60-day sync window, is rebuilt twice; the two
/// reads must agree. Rows read before the first rebuild are never compared: a deploy that changes a projector would
/// fail that.
/// </summary>
public sealed class ReprocessStabilityTests
{
	private const string From = "2026-08-17";
	private const string To = "2026-08-23";

	[Fact]
	public async Task ReprocessingAPastWeekTwiceShouldGiveTheSameReadsAsync()
	{
		LocalOnly.RequireLocal();
		using var client = E2EHttpClient.Create();
		var token = TestContext.Current.CancellationToken;

		await ReprocessAsync(client, token);
		var (firstWellness, firstBody) = await ReadWeekAsync(client, token);
		firstWellness["days"]!.AsArray().Count.ShouldBeGreaterThan(0, "the seeded archive holds no wellness for the fixed week");

		await ReprocessAsync(client, token);
		var (secondWellness, secondBody) = await ReadWeekAsync(client, token);

		secondWellness.ToJsonString().ShouldBe(firstWellness.ToJsonString());
		secondBody.ToJsonString().ShouldBe(firstBody.ToJsonString());
	}

	private static async Task ReprocessAsync(HttpClient client, CancellationToken token)
	{
		// Never retried and never sent without from and to: an empty body rebuilds every projection.
		using var response = await client.PostAsJsonAsync("api/reprocess", new JsonObject { ["from"] = From, ["to"] = To }, token);
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
	}

	private static async Task<(JsonObject Wellness, JsonNode Body)> ReadWeekAsync(HttpClient client, CancellationToken token)
	{
		using var wellness = await client.GetWithRetryAsync($"api/wellness?from={From}&to={To}", token);
		wellness.StatusCode.ShouldBe(HttpStatusCode.OK);
		using var body = await client.GetWithRetryAsync($"api/body?from={From}&to={To}", token);
		body.StatusCode.ShouldBe(HttpStatusCode.OK);
		return (
			(await wellness.Content.ReadFromJsonAsync<JsonObject>(token))!,
			(await body.Content.ReadFromJsonAsync<JsonNode>(token))!);
	}
}
