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
		threshold["verdict"]!.GetValue<string>().ShouldBe("improving");
		threshold["verdictSummary"]!.GetValue<string>().ShouldBe("fastest 1 km -5.0 s, max HR -2.0 bpm (first 1 vs last 1 of 2)");
		var sessions = threshold["sessions"]!.AsArray();
		sessions.Count.ShouldBe(2);
		sessions[0]!["distanceKm"]!.GetValue<decimal>().ShouldBe(8m);
		sessions[0]!["avgPaceSPerKm"]!.GetValue<decimal>().ShouldBe(250m);
		sessions[0]!["z4Min"]!.GetValue<decimal>().ShouldBe(30.1m);
		sessions[0]!["workoutRule"]!.GetValue<string>().ShouldBe("Threshold");
		sessions[1]!["z4Min"].ShouldBeNull();
		threshold["deltas"]!["windowSize"]!.GetValue<int>().ShouldBe(1);
		groups[1]!["basis"]!.GetValue<string>().ShouldBe("steadyState");
		groups[1]!["deltas"].ShouldBeNull();
		groups[1]!["verdict"]!.GetValue<string>().ShouldBe("insufficientData");
		groups[1]!["verdictSummary"].ShouldBeNull();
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

	private static HttpClient CreateClient(AutonomicsWebApplicationFactory factory) =>
		factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
}
