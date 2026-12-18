using System.Net;
using System.Text.Json.Nodes;

using Autonomics.Storage.Entities;
using Autonomics.Testing;

using Microsoft.AspNetCore.Mvc.Testing;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

/// <summary>
/// <c>GET /api/hypotheses</c> runs the M4.3 engine over the whole history on every call: <c>503</c> without a database,
/// and over 20 seeded weeks the dense weeks, the 14 tests in definition order and the Acwr-driven H6a/H6b fits.
/// </summary>
public sealed class HypothesesComponentTests(PostgresFixture postgres)
{
	private const string Path = "/autonomics/api/hypotheses";

	// The 14 POC keys in HypothesisEngine.Definitions order.
	private static readonly string[] Keys = ["H1", "H2", "H2b", "H3", "H4", "H5", "H6a", "H6b", "H7", "H8", "H9a", "H9b", "H10", "H10b"];

	[Fact]
	public async Task GetHypothesesWithoutADatabaseShouldAnswer503Async()
	{
		// Arrange
		await using var factory = AutonomicsWebApplicationFactory.WithoutDatabase();
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri(Path, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
		response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
	}

	[Fact]
	public async Task GetHypothesesShouldRunTheEngineOverEverySeededWeekAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		await RollupSeed.AddWellnessAsync(factory, SeededDays());

		// Act
		using var response = await client.GetAsync(new Uri(Path, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		response.Content.Headers.ContentType!.MediaType.ShouldBe("application/json");
		var json = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
		json["weeks"]!.GetValue<int>().ShouldBe(20);
		json["firstWeek"]!.GetValue<string>().ShouldBe("2026-01-05");
		json["lastWeek"]!.GetValue<string>().ShouldBe("2026-05-18");
		json["familySize"]!.GetValue<int>().ShouldBeGreaterThanOrEqualTo(2);
		var tests = json["tests"]!.AsArray();
		tests.Count.ShouldBe(14);
		tests.Select(t => t!["key"]!.GetValue<string>()).ShouldBe(Keys);
		foreach (var key in new[] { "H6a", "H6b" })
		{
			var test = tests.Single(t => t!["key"]!.GetValue<string>() == key)!;
			test["failure"]!.GetValue<string>().ShouldBe("none");
			test["coefficient"].ShouldNotBeNull($"{key} fits on the seeded Acwr series");
		}
	}

	// 140 invented days over 2026-01-05..2026-05-24: every weekly mean varies (sleep duration too, since M4.60
	// moves H2b and H10 onto it) and the first differences of the resting-HR and HRV weeks vary too, so H2b, H6a,
	// H6b and H10 fit while everything without a series stays InsufficientData.
	private static DailyWellnessEntity[] SeededDays()
	{
		var days = new DailyWellnessEntity[140];
		for (var i = 0; i < days.Length; i++)
		{
			var week = i / 7;
			var day = i % 7;
			var quadratic = week * week;
			var hrvCycle = week % 4;
			var sleepCycle = week % 3;
			var stressCycle = week % 6;
			var acwrCycle = week % 5;
			var entity = RollupSeed.Day(new DateOnly(2026, 1, 5).AddDays(i));
			entity.RestingHrBpm = 50 + (2 * quadratic) + day;
			entity.HrvLastNightMs = 40 + (hrvCycle * 3) + day;
			entity.SleepScore = 60 + (sleepCycle * 2) + day;
			entity.SleepS = 25200 + (sleepCycle * 900) + (day * 60);
			entity.StressAvg = 20 + stressCycle + day;
			entity.Acwr = 0.8m + (acwrCycle * 0.1m) + (day * 0.01m);
			days[i] = entity;
		}

		return days;
	}

	private static HttpClient CreateClient(AutonomicsWebApplicationFactory factory) =>
		factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
}
