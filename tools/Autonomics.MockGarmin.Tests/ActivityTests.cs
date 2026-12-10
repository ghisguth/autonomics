using System.Net;
using System.Text.Json.Nodes;

using Shouldly;

using Xunit;

namespace Autonomics.MockGarmin.Tests;

public sealed class ActivityTests
{
	private const string OlderId = "90000000010";
	private const string NewerId = "90000000011";

	[Fact]
	public async Task ListShouldReturnTheMetasNewestFirstAsync()
	{
		var items = await ListAsync("start=0&limit=100");

		items.Select(item => item!["activityId"]!.GetValue<long>()).ShouldBe([90000000011L, 90000000010L]);
		var expected = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(GarminSamples.Root, "activities", NewerId + "_meta.json"), TestContext.Current.CancellationToken));
		JsonNode.DeepEquals(items[0], expected).ShouldBeTrue();
	}

	[Fact]
	public async Task ListShouldPageWithStartAndLimitAsync()
	{
		var second = await ListAsync("start=1&limit=1");
		var past = await ListAsync("start=2&limit=10");

		second.Select(item => item!["activityId"]!.GetValue<long>()).ShouldBe([90000000010L]);
		past.ShouldBeEmpty();
	}

	[Theory]
	[InlineData("start=0&limit=1001", HttpStatusCode.BadRequest)]
	[InlineData("start=0&limit=1000", HttpStatusCode.OK)]
	[InlineData("start=-1&limit=10", HttpStatusCode.BadRequest)]
	[InlineData("start=x&limit=10", HttpStatusCode.BadRequest)]
	[InlineData("start=0&limit=0", HttpStatusCode.BadRequest)]
	public async Task ListShouldValidatePagingAsync(string query, HttpStatusCode expected)
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateAuthorizedClient();

		using var response = await client.GetAsync(new Uri("/activitylist-service/activities/search/activities?" + query, UriKind.Relative), TestContext.Current.CancellationToken);

		response.StatusCode.ShouldBe(expected);
	}

	[Theory]
	[InlineData(OlderId)]
	[InlineData(NewerId)]
	public async Task DownloadShouldReturnTheSampleZipBytesAsync(string id)
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateAuthorizedClient();

		using var response = await client.GetAsync(new Uri("/download-service/files/activity/" + id, UriKind.Relative), TestContext.Current.CancellationToken);

		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		response.Content.Headers.ContentType!.MediaType.ShouldBe("application/zip");
		var bytes = await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);
		bytes.ShouldBe(await File.ReadAllBytesAsync(Path.Combine(GarminSamples.Root, "activities", id + ".zip"), TestContext.Current.CancellationToken));
	}

	[Theory]
	[InlineData("90000000099")]
	[InlineData("..%2f..%2fetc")]
	[InlineData("abc")]
	public async Task DownloadShouldBeNotFoundForAnUnknownIdAsync(string id)
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateAuthorizedClient();

		using var response = await client.GetAsync(new Uri("/download-service/files/activity/" + id, UriKind.Relative), TestContext.Current.CancellationToken);

		response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
	}

	[Fact]
	public async Task DownloadShouldWorkWithARelativeSamplesPathOverrideAsync()
	{
		await using var factory = new MockGarminFactory { SamplesPath = Path.GetRelativePath(Environment.CurrentDirectory, GarminSamples.Root) };
		using var client = factory.CreateAuthorizedClient();

		using var response = await client.GetAsync(new Uri("/download-service/files/activity/" + OlderId, UriKind.Relative), TestContext.Current.CancellationToken);

		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken)).ShouldBe(await File.ReadAllBytesAsync(Path.Combine(GarminSamples.Root, "activities", OlderId + ".zip"), TestContext.Current.CancellationToken));
	}

	private static async Task<JsonArray> ListAsync(string query)
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateAuthorizedClient();

		using var response = await client.GetAsync(new Uri("/activitylist-service/activities/search/activities?" + query, UriKind.Relative), TestContext.Current.CancellationToken);

		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		return JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!.AsArray();
	}
}
