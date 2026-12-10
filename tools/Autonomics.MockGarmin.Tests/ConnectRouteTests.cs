using System.Net;
using System.Text.Json.Nodes;

using Shouldly;

using Xunit;

namespace Autonomics.MockGarmin.Tests;

public sealed class ConnectRouteTests
{
	public static TheoryData<string> RouteKeys()
	{
		var data = new TheoryData<string>();
		foreach (var route in ConnectRoutes.All)
		{
			data.Add(route.Key);
		}

		return data;
	}

	[Fact]
	public void EverySampleMetricDirectoryShouldHaveARoute()
	{
		var keys = Directory.GetDirectories(GarminSamples.MetricsDirectory).Select(Path.GetFileName).ToList();

		keys.Count.ShouldBe(20);
		var routed = ConnectRoutes.All.Select(route => route.Key).ToHashSet(StringComparer.Ordinal);
		foreach (var key in keys)
		{
			routed.ShouldContain(key!, $"metrics/{key} has a sample but no route");
		}
	}

	[Theory]
	[MemberData(nameof(RouteKeys))]
	public async Task RouteShouldServeItsSampleAsync(string key)
	{
		var route = ConnectRoutes.All.Single(candidate => candidate.Key == key);
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateAuthorizedClient();

		using var response = await client.GetAsync(route.Url("u", GarminSamples.Day), TestContext.Current.CancellationToken);

		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
		JsonNode.DeepEquals(body, JsonNode.Parse(ExpectedBody(route))).ShouldBeTrue(key);
	}

	[Fact]
	public async Task SummaryShouldRewriteCalendarDateToTheRequestedDayAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateAuthorizedClient();

		using var response = await client.GetAsync(new Uri("/usersummary-service/usersummary/daily/u?calendarDate=2026-11-01", UriKind.Relative), TestContext.Current.CancellationToken);

		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!.AsObject();
		body["calendarDate"]!.GetValue<string>().ShouldBe("2026-11-01");
		var expected = JsonNode.Parse(GarminSamples.ReadMetric("summary"))!.AsObject();
		expected["calendarDate"] = "2026-11-01";
		JsonNode.DeepEquals(body, expected).ShouldBeTrue();
	}

	[Theory]
	[InlineData("/usersummary-service/usersummary/daily/u")]
	[InlineData("/usersummary-service/usersummary/daily/u?calendarDate=yesterday")]
	[InlineData("/usersummary-service/usersummary/daily/u?calendarDate=2026-13-01")]
	[InlineData("/usersummary-service/usersummary/daily/2026-12-06")]
	[InlineData("/hrv-service/hrv/yesterday")]
	[InlineData("/wellness-service/wellness/dailySleepData/u?nonSleepBufferMinutes=60")]
	[InlineData("/userstats-service/wellness/daily/u?fromDate=2026-12-06&metricId=60")]
	[InlineData("/userstats-service/wellness/daily/u?fromDate=2026-12-06&untilDate=nope&metricId=60")]
	[InlineData("/userstats-service/wellness/daily/u?fromDate=2026-12-06&untilDate=2026-12-05&metricId=60")]
	[InlineData("/wellness-service/wellness/bodyBattery/reports/daily?startDate=2026-12-06")]
	[InlineData("/bloodpressure-service/bloodpressure/range/2026-12-06/2026-12-05?includeAll=true")]
	[InlineData("/metrics-service/metrics/maxmet/daily/2026-12-06/bad")]
	[InlineData("/weight-service/weight/dateRange?startDate=2026-12-06&endDate=2026-12-05")]
	public async Task BadOrMissingDatesShouldBeRejectedAsync(string request)
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateAuthorizedClient();

		using var response = await client.GetAsync(new Uri(request, UriKind.Relative), TestContext.Current.CancellationToken);

		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
	}

	[Fact]
	public async Task RangeShouldServeTheOneDaySampleForAnyValidRangeAsync()
	{
		await using var factory = new MockGarminFactory();
		using var client = factory.CreateAuthorizedClient();

		using var response = await client.GetAsync(new Uri("/userstats-service/wellness/daily/u?fromDate=2026-11-01&untilDate=2026-11-30&metricId=60", UriKind.Relative), TestContext.Current.CancellationToken);

		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
		JsonNode.DeepEquals(body, JsonNode.Parse(GarminSamples.ReadMetric("rhr_day"))).ShouldBeTrue();
	}

	private static string ExpectedBody(ConnectRoute route)
	{
		// Independent of ConnectRoute.File: the sample is named by the key, except the two routes without a metrics directory.
		var text = route.Key switch
		{
			"social_profile" => """{"displayName": "sample-user", "profileId": 90000000001}""",
			"gear" => "[]",
			"user_profile" or "devices" or "personal_records" => File.ReadAllText(Path.Combine(GarminSamples.MetricsDirectory, route.Key + ".json")),
			"stats_and_body" => GarminSamples.ReadMetric("weigh_ins"),
			_ => GarminSamples.ReadMetric(route.Key),
		};
		if (JsonNode.Parse(text) is JsonObject { } payload && payload.ContainsKey("calendarDate"))
		{
			payload["calendarDate"] = GarminSamples.Day;
			return payload.ToJsonString();
		}

		return text;
	}
}
