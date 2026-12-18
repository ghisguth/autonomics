using System.Net;
using System.Text.Json.Nodes;

using Autonomics.Models;
using Autonomics.Storage;
using Autonomics.Storage.Entities;
using Autonomics.Testing;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

public sealed class SummaryComponentTests(PostgresFixture postgres)
{
	private const string Path = "/autonomics/api/summary";

	private static readonly DateOnly Monday = new(2026, 12, 7);

	[Fact]
	public async Task GetSummaryShouldCarryTheTrainingCalendarWeekOfTheRangeEndAsync()
	{
		// Arrange: the block starting 2026-11-16 makes 2026-12-13 its week 4, a deload week
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var store = factory.Services.GetRequiredService<ISettingsStore>();
		var plan = new TrainingCalendarSettings { Blocks = [new TrainingBlockSetting { Name = "Spring base", StartDate = new DateOnly(2026, 11, 16), EndDate = new DateOnly(2027, 1, 10), RetestDate = new DateOnly(2026, 12, 27) }] };
		await store.ReplaceAsync(new SettingsDto { TrainingCalendar = plan }, TestContext.Current.CancellationToken);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?from=2026-12-07&to=2026-12-13", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
		var calendar = json["trainingCalendar"]!;
		calendar["blockName"]!.GetValue<string>().ShouldBe("Spring base");
		calendar["weekNumber"]!.GetValue<int>().ShouldBe(4);
		calendar["weekType"]!.GetValue<string>().ShouldBe("deload");
		calendar["retestDate"]!.GetValue<string>().ShouldBe("2026-12-27");
		calendar["daysUntilRetest"]!.GetValue<int>().ShouldBe(14);
	}

	[Fact]
	public async Task GetSummaryShouldCarryNoTrainingCalendarWhenNoBlockCoversTheRangeAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?from=2026-12-07&to=2026-12-09", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
		json["trainingCalendar"].ShouldBeNull();
	}

	[Fact]
	public async Task GetSummaryShouldCoverTheRangeInclusiveAtBothEndsAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		await RollupSeed.AddWellnessAsync(factory, Day(-1, 10, 10, 40.0m), Day(0, 60, 60, 51.0m), Day(1, null, null, null), Day(2, 61, 61, 50.4m), Day(3, 99, 99, 49.0m));
		var run = RollupSeed.Activity(Monday, "running", "other");
		run.DistanceM = 5005;
		run.MovingS = 1500;
		run.DurationS = 1600;
		run.TrainingLoad = 40.04m;
		var earlier = RollupSeed.Activity(Monday.AddDays(-1), "running", "other");
		earlier.DistanceM = 9999;
		var lastDay = RollupSeed.Activity(Monday.AddDays(2), "strength_training");
		lastDay.TrainingLoad = 20;
		var hike = RollupSeed.Activity(Monday.AddDays(2), "hiking");
		hike.TrainingLoad = 10;
		var later = RollupSeed.Activity(Monday.AddDays(3), "lap_swimming");
		await RollupSeed.AddActivitiesAsync(factory, run, earlier, lastDay, hike, later);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?from=2026-12-07&to=2026-12-09", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		response.Content.Headers.ContentType!.MediaType.ShouldBe("application/json");
		var json = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
		json["from"]!.GetValue<string>().ShouldBe("2026-12-07");
		json["to"]!.GetValue<string>().ShouldBe("2026-12-09");
		json["days"]!.GetValue<int>().ShouldBe(3);
		json["daysWithData"]!.GetValue<int>().ShouldBe(3);
		json["vo2Max"]!["first"]!.GetValue<decimal>().ShouldBe(51.0m);
		json["vo2Max"]!["firstDate"]!.GetValue<string>().ShouldBe("2026-12-07");
		json["vo2Max"]!["latest"]!.GetValue<decimal>().ShouldBe(50.4m);
		json["vo2Max"]!["latestDate"]!.GetValue<string>().ShouldBe("2026-12-09");
		json["vo2Max"]!["change"]!.GetValue<decimal>().ShouldBe(-0.6m);
		json["sleepScoreAvg"]!.GetValue<decimal>().ShouldBe(60.5m);
		json["hrvLastNightMsAvg"]!.GetValue<decimal>().ShouldBe(60.5m);
		json["stressAvg"].ShouldBeNull();
		json["runSessions"]!.GetValue<int>().ShouldBe(1);
		json["runDistanceKm"]!.GetValue<decimal>().ShouldBe(5.01m);
		json["runTimeS"]!.GetValue<decimal>().ShouldBe(1500m);
		json["strengthSessions"]!.GetValue<int>().ShouldBe(1);
		json["swimSessions"]!.GetValue<int>().ShouldBe(0);
		json["totalLoad"]!.GetValue<decimal>().ShouldBe(70m);
	}

	[Fact]
	public async Task GetSummaryOnAnEmptyRangeShouldReturnNullsAndZerosAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?from=2026-12-07&to=2026-12-07", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
		(json["days"]!.GetValue<int>(), json["daysWithData"]!.GetValue<int>()).ShouldBe((1, 0));
		json["vo2Max"]!["first"].ShouldBeNull();
		json["sleepScoreAvg"].ShouldBeNull();
		json["runSessions"]!.GetValue<int>().ShouldBe(0);
		json["totalLoad"]!.GetValue<decimal>().ShouldBe(0m);
	}

	[Theory]
	[InlineData("", "from")]
	[InlineData("?to=2026-12-09", "from")]
	[InlineData("?from=2026-12-07", "to")]
	[InlineData("?from=yesterday&to=2026-12-09", "from")]
	[InlineData("?from=2026-12-07&to=2026-13-40", "to")]
	[InlineData("?from=2026-12-09&to=2026-12-07", "to")]
	public async Task GetSummaryShouldRefuseAMissingBadOrReversedRangeAsync(string query, string field)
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
	public async Task GetSummaryWithoutADatabaseShouldAnswer503Async()
	{
		// Arrange
		await using var factory = AutonomicsWebApplicationFactory.WithoutDatabase();
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?from=2026-12-07&to=2026-12-09", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
		response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
	}

	private static DailyWellnessEntity Day(int offset, int? sleep, int? hrv, decimal? vo2)
	{
		var row = RollupSeed.Day(Monday.AddDays(offset));
		row.SleepScore = sleep;
		row.HrvLastNightMs = hrv;
		row.Vo2Max = vo2;
		return row;
	}

	private static HttpClient CreateClient(AutonomicsWebApplicationFactory factory) =>
		factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
}
