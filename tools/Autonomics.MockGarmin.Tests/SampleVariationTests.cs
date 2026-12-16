using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;

using Shouldly;

using Xunit;

namespace Autonomics.MockGarmin.Tests;

/// <summary>The opt-in <c>MockGarmin:VarySamples</c> behaviour (M5.25): daily values move per date, deterministically, and synthetic activities span the sync window.</summary>
public sealed class SampleVariationTests
{
	private const long SyntheticIdBase = 90000000100;

	private static readonly DateOnly WindowStart = new(2026, 10, 8);
	private static readonly DateOnly WindowEnd = new(2026, 12, 6);

	[Fact]
	public async Task DailyValuesShouldVaryByDateAsync()
	{
		await using var factory = VaryingFactory();
		using var client = factory.CreateAuthorizedClient();

		var first = await GetAsync(client, "/hrv-service/hrv/2026-11-01");
		var second = await GetAsync(client, "/hrv-service/hrv/2026-11-02");
		var again = await GetAsync(client, "/hrv-service/hrv/2026-11-01");

		var firstAvg = LastNightAvg(first);
		var secondAvg = LastNightAvg(second);
		firstAvg.ShouldNotBe(secondAvg, "two dates must not serve the same HRV");
		firstAvg.ShouldBeInRange(59, 75);
		secondAvg.ShouldBeInRange(59, 75);
		again.ShouldBe(first, "the same date requested twice must be byte-identical");
	}

	[Fact]
	public async Task SleepAndReadinessShouldVaryWithinRangeAsync()
	{
		await using var factory = VaryingFactory();
		using var client = factory.CreateAuthorizedClient();

		var sleepEarly = SleepOverall(await GetAsync(client, "/wellness-service/wellness/dailySleepData/u?date=2026-10-15&nonSleepBufferMinutes=60"));
		var sleepLate = SleepOverall(await GetAsync(client, "/wellness-service/wellness/dailySleepData/u?date=2026-11-15&nonSleepBufferMinutes=60"));
		sleepEarly.ShouldBeInRange(43, 63);
		sleepLate.ShouldBeInRange(43, 63);
		sleepEarly.ShouldNotBe(sleepLate, "sleep scores must move day to day");

		var readinessEarly = ReadinessScores(await GetAsync(client, "/metrics-service/metrics/trainingreadiness/2026-10-15"));
		var readinessLate = ReadinessScores(await GetAsync(client, "/metrics-service/metrics/trainingreadiness/2026-11-15"));
		foreach (var score in readinessEarly.Concat(readinessLate))
		{
			score.ShouldBeInRange(10, 80);
		}

		readinessEarly[0].ShouldNotBe(readinessLate[0], "readiness scores must move day to day");

		var sawRedDay = false;
		for (var day = WindowStart; day <= WindowEnd; day = day.AddDays(1))
		{
			var scores = ReadinessScores(await GetAsync(client, "/metrics-service/metrics/trainingreadiness/" + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
			if (scores.Any(score => score <= 25))
			{
				sawRedDay = true;
				break;
			}
		}

		sawRedDay.ShouldBeTrue("a 60-day window must contain at least one red day (readiness score <= 25)");
	}

	[Fact]
	public async Task ReadinessRedScoresShouldSpreadOverTenToTwentyFiveAsync()
	{
		await using var factory = VaryingFactory();
		using var client = factory.CreateAuthorizedClient();

		var redScores = new List<int>();
		for (var day = WindowStart; day <= WindowEnd; day = day.AddDays(1))
		{
			var scores = ReadinessScores(await GetAsync(client, "/metrics-service/metrics/trainingreadiness/" + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
			redScores.AddRange(scores.Where(score => score < 30));
		}

		redScores.ShouldNotBeEmpty("the 60-day window must contain red days");
		foreach (var score in redScores)
		{
			score.ShouldBeInRange(10, 25);
		}

		redScores.Distinct().Count().ShouldBeGreaterThanOrEqualTo(3, "the red score must vary across more than two values");
	}

	[Fact]
	public async Task SyntheticActivitiesShouldSpanTheWindowAsync()
	{
		await using var factory = VaryingFactory();
		using var client = factory.CreateAuthorizedClient();

		var list = (await GetListAsync(client)).ToArray();
		var synthetic = list.Where(meta => IsSynthetic(meta!["activityId"]!.GetValue<long>())).ToArray();
		synthetic.Length.ShouldBeGreaterThanOrEqualTo(6);

		var starts = list.Select(meta => meta!["startTimeGMT"]!.GetValue<string>()).ToList();
		var expectedOrder = starts.OrderByDescending(start => start, StringComparer.Ordinal).ToList();
		starts.ShouldBe(expectedOrder, "the list must be newest first");

		var today = DateOnly.FromDateTime(factory.Time.GetUtcNow().UtcDateTime);
		foreach (var meta in synthetic)
		{
			var day = DateOnly.ParseExact(meta!["startTimeGMT"]!.GetValue<string>().AsSpan(0, 10), "yyyy-MM-dd", CultureInfo.InvariantCulture);
			day.ShouldBeGreaterThanOrEqualTo(today.AddDays(-59), "synthetic activities stay inside the 60-day sync window");
			day.ShouldBeLessThanOrEqualTo(today);
		}

		var firstEight = list.Take(8).Select(meta => TypeKey(meta)).ToList();
		firstEight.ShouldContain("running");
		firstEight.ShouldContain("strength_training");

		var ordered = synthetic.OrderBy(meta => meta!["activityId"]!.GetValue<long>()).Select(meta => TypeKey(meta)).ToList();
		ordered.ShouldBe(["running", "strength_training", "running", "strength_training", "running", "strength_training", "running", "strength_training"], "the types alternate by id parity");

		var runDistances = synthetic.Where(meta => TypeKey(meta) == "running").Select(meta => meta!["distance"]!.GetValue<double>()).ToList();
		runDistances.Distinct().Count().ShouldBe(runDistances.Count, "synthetic runs must not be identical clones");

		foreach (var meta in synthetic)
		{
			var id = meta!["activityId"]!.GetValue<long>();
			var templateId = (id - SyntheticIdBase) % 2 == 1 ? "90000000010" : "90000000011";
			using var response = await client.GetAsync(new Uri("/download-service/files/activity/" + id.ToString(CultureInfo.InvariantCulture), UriKind.Relative), TestContext.Current.CancellationToken);
			response.StatusCode.ShouldBe(HttpStatusCode.OK);
			var bytes = await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);
			bytes.ShouldBe(await File.ReadAllBytesAsync(Path.Combine(GarminSamples.Root, "activities", templateId + ".zip"), TestContext.Current.CancellationToken));
		}
	}

	// passes-at-base: guard — pins that with the flag off (the default) the committed samples are served unchanged
	[Fact]
	public async Task FlagOffShouldServeTheCommittedSamplesAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateAuthorizedClient();

		var body = await GetAsync(client, "/hrv-service/hrv/2026-11-01");
		body.ShouldBe(GarminSamples.ReadMetric("hrv"));
	}

	private static MockGarminFactory VaryingFactory() => new() { Settings = new Dictionary<string, string> { ["MockGarmin:VarySamples"] = "true" } };

	private static bool IsSynthetic(long id) => id > SyntheticIdBase;

	private static string TypeKey(JsonNode? meta) => meta!["activityType"]!["typeKey"]!.GetValue<string>();

	private static int LastNightAvg(string body) => JsonNode.Parse(body)!.AsObject()["hrvSummary"]!["lastNightAvg"]!.GetValue<int>();

	private static int SleepOverall(string body) => JsonNode.Parse(body)!.AsObject()["dailySleepDTO"]!["sleepScores"]!["overall"]!["value"]!.GetValue<int>();

	private static List<int> ReadinessScores(string body) => [.. JsonNode.Parse(body)!.AsArray().Select(entry => entry!["score"]!.GetValue<int>())];

	private static async Task<string> GetAsync(HttpClient client, string path)
	{
		using var response = await client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
	}

	private static async Task<JsonArray> GetListAsync(HttpClient client)
	{
		var body = await GetAsync(client, "/activitylist-service/activities/search/activities?start=0&limit=100");
		return JsonNode.Parse(body)!.AsArray();
	}
}
