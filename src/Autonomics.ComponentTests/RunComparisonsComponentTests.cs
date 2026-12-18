using System.Net;
using System.Text.Json.Nodes;

using Autonomics.Testing;

using Microsoft.AspNetCore.Mvc.Testing;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

public sealed class RunComparisonsComponentTests(PostgresFixture postgres)
{
	private const string Path = "/autonomics/api/runs/comparisons";

	private const string SettingsPath = "/autonomics/api/settings";

	private static readonly DateOnly Monday = new(2026, 12, 7);

	[Fact]
	public async Task GetComparisonsShouldGroupOnlyRunsInclusiveOfBothEndsAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var first = RollupSeed.Activity(Monday, "running", "threshold");
		first.Name = "Invented Place Threshold";
		first.Fastest1kS = 210.04m;
		first.MaxHrBpm = 180;
		first.AvgSpeedMps = 4m;
		first.DistanceM = 8000m;
		first.Z4S = 1805;
		first.WorkoutRule = "Threshold";
		var second = RollupSeed.Activity(Monday.AddDays(4), "running", "threshold");
		second.Fastest1kS = 205m;
		second.MaxHrBpm = 178;
		var easy = RollupSeed.Activity(Monday.AddDays(2), "trail_running", "trail");
		var other = RollupSeed.Activity(Monday.AddDays(3), "running", "other");
		var strength = RollupSeed.Activity(Monday.AddDays(2), "strength_training");
		var before = RollupSeed.Activity(Monday.AddDays(-1), "running", "threshold");
		var after = RollupSeed.Activity(Monday.AddDays(5), "running", "threshold");
		await RollupSeed.AddActivitiesAsync(factory, second, strength, first, easy, other, before, after);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?from=2026-12-07&to=2026-12-11", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
		body.ShouldNotContain("Invented Place");
		var json = JsonNode.Parse(body)!;
		(json["from"]!.GetValue<string>(), json["to"]!.GetValue<string>(), json["totalRuns"]!.GetValue<int>()).ShouldBe(("2026-12-07", "2026-12-11", 4));
		var groups = json["groups"]!.AsArray();
		groups.Select(g => g!["workoutType"]!.GetValue<string>()).ShouldBe(["threshold", "trail", "other"]);
		var threshold = groups[0]!;
		threshold["basis"]!.GetValue<string>().ShouldBe("peak");

		// Two sessions are below the six a like-for-like verdict needs: no deltas, no verdict.
		threshold["deltas"].ShouldBeNull();
		threshold["verdict"]!.GetValue<string>().ShouldBe("insufficientData");
		threshold["verdictSummary"].ShouldBeNull();
		var sessions = threshold["sessions"]!.AsArray();
		sessions.Count.ShouldBe(2);
		sessions[0]!["distanceKm"]!.GetValue<decimal>().ShouldBe(8m);
		sessions[0]!["avgPaceSPerKm"]!.GetValue<decimal>().ShouldBe(250m);
		sessions[0]!["z4Min"]!.GetValue<decimal>().ShouldBe(30.1m);
		sessions[0]!["workoutRule"]!.GetValue<string>().ShouldBe("Threshold");
		sessions[1]!["z4Min"].ShouldBeNull();
		groups[1]!["basis"]!.GetValue<string>().ShouldBe("steadyState");
		groups[1]!["deltas"].ShouldBeNull();
		groups[1]!["verdict"]!.GetValue<string>().ShouldBe("insufficientData");
		groups[1]!["verdictSummary"].ShouldBeNull();
	}

	[Fact]
	public async Task GetComparisonsShouldGradePlannedZ2WithTheStoredCeilingsAndExcludeFlaggedRunsAsync()
	{
		// Arrange: a stored heart-rate ceiling of 140 grades eight long runs at a constant pace, one of them hot.
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		using var get = await client.GetAsync(new Uri(SettingsPath, UriKind.Relative), TestContext.Current.CancellationToken);
		get.StatusCode.ShouldBe(HttpStatusCode.OK);
		var settings = JsonNode.Parse(await get.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
		((JsonObject)settings["runClassification"]!)["z2MaxAvgHrBpm"] = 140;
		using var body = new StringContent(settings.ToJsonString(), System.Text.Encoding.UTF8, "application/json");
		using var put = await client.PutAsync(new Uri(SettingsPath, UriKind.Relative), body, TestContext.Current.CancellationToken);
		put.StatusCode.ShouldBe(HttpStatusCode.OK);
		var runs = Enumerable.Range(0, 8)
			.Select(i =>
			{
				var run = RollupSeed.Activity(Monday.AddDays(i), "running", "longZ2");
				run.AvgSpeedMps = 4m;
				run.AvgHrBpm = i == 1 ? 150 : i < 3 ? 120 : 130;
				run.WorkoutRule = "Long run";
				return run;
			})
			.ToArray();
		await RollupSeed.AddActivitiesAsync(factory, runs);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?from=2026-12-07&to=2026-12-14", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
		var group = json["groups"]!.AsArray().ShouldHaveSingleItem()!;
		group["workoutType"]!.GetValue<string>().ShouldBe("longZ2");
		var sessions = group["sessions"]!.AsArray();
		sessions.Count.ShouldBe(8);
		sessions.Select(s => s!["z2ComplianceFlag"]?.GetValue<string>())
			.ShouldBe(Enumerable.Range(0, 8).Select(i => i == 1 ? "planned Z2, avg HR 150 bpm (limit 140)" : null));

		// The seven compliant sessions compare (of 7, not of 8): the hot run never enters the deltas or the verdict.
		var deltas = group["deltas"]!;
		deltas["windowSize"]!.GetValue<int>().ShouldBe(3);
		deltas["avgHrBpm"]!.GetValue<decimal>().ShouldBe(10m);
		group["verdict"]!.GetValue<string>().ShouldBe("regressing");
		group["verdictSummary"]!.GetValue<string>().ShouldBe("pace 0.0 s/km, avg HR +10.0 bpm (first 3 vs last 3 of 7)");
	}

	[Fact]
	public async Task GetComparisonsShouldSplitLongZ2PerRouteAndNeverExposeTheActivityNameAsync()
	{
		// Arrange: two route rules, three runs on a river loop (one over its band), two on a hill loop and one no rule matches.
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		using var get = await client.GetAsync(new Uri(SettingsPath, UriKind.Relative), TestContext.Current.CancellationToken);
		get.StatusCode.ShouldBe(HttpStatusCode.OK);
		var settings = JsonNode.Parse(await get.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
		((JsonObject)settings["runClassification"]!)["routes"] = new JsonArray(
			new JsonObject { ["name"] = "River bend", ["namePattern"] = @"(?i)\briver\b", ["minElevationGainM"] = 0, ["maxElevationGainM"] = 50 },
			new JsonObject { ["name"] = "Hills", ["namePattern"] = @"(?i)\bhill\b", ["minElevationGainM"] = 100 });
		using var body = new StringContent(settings.ToJsonString(), System.Text.Encoding.UTF8, "application/json");
		using var put = await client.PutAsync(new Uri(SettingsPath, UriKind.Relative), body, TestContext.Current.CancellationToken);
		put.StatusCode.ShouldBe(HttpStatusCode.OK);
		await RollupSeed.AddActivitiesAsync(
			factory,
			RoutedRun(Monday, "River bend morning", 30m),
			RoutedRun(Monday.AddDays(2), "river bend tuesday", 30m),
			RoutedRun(Monday.AddDays(4), "River bend thursday", 51m),
			RoutedRun(Monday.AddDays(6), "Hill climb saturday", 250m),
			RoutedRun(Monday.AddDays(8), "hill loop sunday", 250m),
			RoutedRun(Monday.AddDays(9), "Plain jog monday", null));

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?from=2026-12-07&to=2026-12-16", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
		text.ShouldNotContain("bend morning");
		text.ShouldNotContain("Hill climb saturday");
		var groups = JsonNode.Parse(text)!["groups"]!.AsArray();
		groups.Select(g => g!["workoutType"]!.GetValue<string>()).ShouldBe(["longZ2", "longZ2", "longZ2"]);
		groups.Select(g => g!["route"]?.GetValue<string>()).ShouldBe([null, "River bend", "Hills"]);
		groups[0]!["sessions"]!.AsArray().Count.ShouldBe(2);
		groups[1]!["sessions"]!.AsArray().Count.ShouldBe(2);
		groups[2]!["sessions"]!.AsArray().Count.ShouldBe(2);
	}

	[Fact]
	public async Task GetComparisonsShouldAnswerNoGroupsForARangeWithoutRunsAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		await RollupSeed.AddActivitiesAsync(factory, RollupSeed.Activity(Monday, "strength_training"));

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?from=2026-12-07&to=2026-12-11", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
		json["totalRuns"]!.GetValue<int>().ShouldBe(0);
		json["groups"]!.AsArray().ShouldBeEmpty();
	}

	[Theory]
	[InlineData("", "from")]
	[InlineData("?from=2026-12-07", "to")]
	[InlineData("?from=07.12.2026&to=2026-12-09", "from")]
	[InlineData("?from=2026-12-09&to=2026-12-07", "to")]
	[InlineData("?from=2000-01-01&to=2026-12-09", "to")]
	public async Task GetComparisonsShouldRefuseAMissingBadOrReversedRangeAsync(string query, string field)
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri(Path + query, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
		response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
		var json = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
		json["errors"]!.AsObject().ContainsKey(field).ShouldBeTrue();
	}

	[Fact]
	public async Task GetComparisonsWithoutADatabaseShouldAnswer503Async()
	{
		// Arrange
		await using var factory = AutonomicsWebApplicationFactory.WithoutDatabase();
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?from=2026-12-07&to=2026-12-09", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
	}

	private static Autonomics.Storage.Entities.ActivityEntity RoutedRun(DateOnly date, string name, decimal? elevationGainM)
	{
		var run = RollupSeed.Activity(date, "running", "longZ2");
		run.Name = name;
		run.ElevationGainM = elevationGainM;
		run.AvgSpeedMps = 3.5m;
		run.WorkoutRule = "Long run";
		return run;
	}

	private static HttpClient CreateClient(AutonomicsWebApplicationFactory factory) =>
		factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
}
