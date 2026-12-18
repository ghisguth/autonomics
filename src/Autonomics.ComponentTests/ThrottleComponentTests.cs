using System.Net;
using System.Text.Json.Nodes;

using Autonomics.Models;
using Autonomics.Storage;
using Autonomics.Storage.Entities;
using Autonomics.Testing;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

/// <summary>The Readiness Throttle routes end to end: real Postgres (the shared fixture), invented wellness rows, HTTP in and JSON out.</summary>
public sealed class ThrottleComponentTests(PostgresFixture postgres)
{
	private const string Path = "/autonomics/api/throttle";

	private static readonly DateOnly Last = new(2026, 3, 10);

	[Fact]
	public async Task GetThrottleShouldReturnTheDayWithItsThreeSignalsAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		await StoreNoGapAsync(factory);
		await RollupSeed.AddWellnessAsync(factory, Steady(30));

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?date=2026-03-10", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = await ReadAsync(response);
		json["date"]!.GetValue<string>().ShouldBe("2026-03-10");
		json["condition"]!.GetValue<string>().ShouldBe("green");
		json["directive"]!.GetValue<string>().ShouldBe("Z4/Z5 work cleared, 100% strength volume.");
		var hrv = json["hrv"]!;
		hrv["verdict"]!.GetValue<string>().ShouldBe("clear");
		hrv["value"]!.GetValue<double>().ShouldBe(60);
		hrv["baseline"]!.GetValue<double>().ShouldBe(60);
		hrv["threshold"]!.GetValue<double>().ShouldBe(60);
		hrv["baselineCount"]!.GetValue<int>().ShouldBe(30);
		hrv["lowStatusDays"]!.GetValue<int>().ShouldBe(0);
		hrv["previousValue"].ShouldBeNull();
		var sleep = json["sleep"]!;
		sleep["verdict"]!.GetValue<string>().ShouldBe("clear");
		sleep["value"]!.GetValue<double>().ShouldBe(70);
		sleep["lowStatusDays"].ShouldBeNull();
		var readiness = json["readiness"]!;
		readiness["verdict"]!.GetValue<string>().ShouldBe("clear");
		readiness["previousValue"]!.GetValue<double>().ShouldBe(80);
		readiness["lowStatusDays"].ShouldBeNull();
		var shortSleep = json["shortSleep"]!;
		shortSleep["verdict"]!.GetValue<string>().ShouldBe("noData");
		shortSleep["shortestSleepS"].ShouldBeNull();
		shortSleep["nightsInWindow"]!.GetValue<int>().ShouldBe(0);
		var hrvFalling = json["hrvFalling"]!;
		hrvFalling["verdict"]!.GetValue<string>().ShouldBe("clear");
		hrvFalling["previousValue"]!.GetValue<double>().ShouldBe(60);
		hrvFalling["dropThreshold"]!.GetValue<double>().ShouldBe(0);
		hrvFalling["lastNightMs"]!.GetValue<double>().ShouldBe(60);
	}

	[Fact]
	public async Task GetThrottleShouldSoftenTheDirectivesStrengthGuidanceOnADeloadWeekAsync()
	{
		// Arrange: the block starting 2026-02-17 makes 2026-03-10 its week 4, a deload week
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		await StoreNoGapAsync(factory);
		await RollupSeed.AddWellnessAsync(factory, Steady(30));
		await SeedCalendarAsync(factory, new DateOnly(2026, 2, 17), new DateOnly(2026, 4, 12), new DateOnly(2026, 4, 5));

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?date=2026-03-10", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = await ReadAsync(response);
		json["directive"]!.GetValue<string>().ShouldBe("Z4/Z5 work cleared; deload week (2 sets, 3–4 RIR).");
		var calendar = json["trainingCalendar"]!;
		calendar["blockName"]!.GetValue<string>().ShouldBe("Deload block");
		calendar["weekNumber"]!.GetValue<int>().ShouldBe(4);
		calendar["weekType"]!.GetValue<string>().ShouldBe("deload");
		calendar["daysUntilRetest"]!.GetValue<int>().ShouldBe(26);
	}

	[Fact]
	public async Task GetThrottleShouldReadFarEnoughBackForTheHrvFallingAverageAsync()
	{
		// Arrange: baselineDays 7 with no gap reaches back only 7 days, but the falling rule's previous average ends
		// hrvFallingDays (5) before the judged day and spans hrvAverageDays (7): D-11..D-5. D-10..D-7 sit at 40, so
		// the average is 340/7; a read that stops at the baseline would average 60 instead.
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var rows = Steady(30);
		foreach (var row in rows.Skip(19).Take(4))
		{
			row.HrvLastNightMs = 40;
		}

		await RollupSeed.AddWellnessAsync(factory, rows);
		await StoreThrottleAsync(factory, new ThrottleSettings { BaselineDays = 7, BaselineGapDays = 0, MinimumBaselineDays = 7 });

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?date=2026-03-10", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = await ReadAsync(response);
		var hrvFalling = json["hrvFalling"]!;
		hrvFalling["previousValue"]!.GetValue<double>().ShouldBe(340.0 / 7.0, 1e-9);
		hrvFalling["dropThreshold"]!.GetValue<double>().ShouldBe(0);
		hrvFalling["lastNightMs"]!.GetValue<double>().ShouldBe(60);
		hrvFalling["verdict"]!.GetValue<string>().ShouldBe("clear");
		json["condition"]!.GetValue<string>().ShouldBe("green");
	}

	[Fact]
	public async Task GetThrottleShouldReturnShortSleepAndHoldIntervalsOnGreenAfterAShortNightAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var rows = Steady(30);
		rows[^2].SleepS = 25200;
		rows[^1].SleepS = 17000;
		await StoreNoGapAsync(factory);
		await RollupSeed.AddWellnessAsync(factory, rows);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?date=2026-03-10", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = await ReadAsync(response);
		json["condition"]!.GetValue<string>().ShouldBe("green");
		json["directive"]!.GetValue<string>().ShouldBe("Threshold and 100% strength cleared; hold intervals (short sleep).");
		var shortSleep = json["shortSleep"]!;
		shortSleep["verdict"]!.GetValue<string>().ShouldBe("fired");
		shortSleep["shortestSleepS"]!.GetValue<int>().ShouldBe(17000);
		shortSleep["nightsInWindow"]!.GetValue<int>().ShouldBe(2);
	}

	[Fact]
	public async Task GetThrottleShouldBeRedWhenTheHrvAverageDropsBelowItsBaselineAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var rows = Steady(30);
		foreach (var row in rows.TakeLast(7))
		{
			row.HrvLastNightMs = 20;
		}

		await StoreNoGapAsync(factory);
		await RollupSeed.AddWellnessAsync(factory, rows);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?date=2026-03-10", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		var json = await ReadAsync(response);
		json["condition"]!.GetValue<string>().ShouldBe("red");
		json["directive"]!.GetValue<string>().ShouldBe("Z1/Z2 cardio only, about 30% fewer working sets (3 to 2) at the same working weights.");
		json["hrv"]!["verdict"]!.GetValue<string>().ShouldBe("fired");
		json["hrv"]!["value"]!.GetValue<double>().ShouldBe(20);
		json["sleep"]!["verdict"]!.GetValue<string>().ShouldBe("clear");
	}

	[Fact]
	public async Task GetThrottleHistoryShouldReturnOneEntryPerCalendarDayAscendingAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		await StoreNoGapAsync(factory);
		await RollupSeed.AddWellnessAsync(factory, Steady(30));

		// Act: the range starts before the first row and runs past the last.
		using var response = await client.GetAsync(new Uri($"{Path}/history?from=2026-02-08&to=2026-03-13", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var list = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!.AsArray();
		list.Count.ShouldBe(34);
		list[0]!["date"]!.GetValue<string>().ShouldBe("2026-02-08");
		list[^1]!["date"]!.GetValue<string>().ShouldBe("2026-03-13");
		list.Select(d => d!["date"]!.GetValue<string>()).ShouldBe(list.Select(d => d!["date"]!.GetValue<string>()).Order().ToList());
		var first = list[0]!;
		first["condition"]!.GetValue<string>().ShouldBe("unknown");
		first["directive"].ShouldBeNull();
		first["hrv"]!["verdict"]!.GetValue<string>().ShouldBe("noData");
		first["hrv"]!["value"].ShouldBeNull();
		first["hrv"]!["baselineCount"]!.GetValue<int>().ShouldBe(0);

		// 2026-03-10 has 30 values (21 are needed). The next two days have no row but still see it inside their windows; on the 13th the 3-day
		// windows of sleep and readiness are empty, so only HRV can be judged and that is below the two signals needed.
		list.Skip(30).Take(4).Select(d => d!["condition"]!.GetValue<string>()).ShouldBe(["green", "green", "green", "unknown"]);
		list[33]!["hrv"]!["verdict"]!.GetValue<string>().ShouldBe("clear");
		list[33]!["sleep"]!["verdict"]!.GetValue<string>().ShouldBe("noData");
	}

	[Fact]
	public async Task GetThrottleShouldCarryTheLatestOvernightDateAsync()
	{
		// Arrange: rows through 2026-03-10, but the newest row has no overnight value (only an HRV status), so 2026-03-09 is the newest day with one.
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var rows = Steady(30);
		rows[^1].HrvLastNightMs = null;
		rows[^1].SleepScore = null;
		rows[^1].ReadinessScore = null;
		await StoreNoGapAsync(factory);
		await RollupSeed.AddWellnessAsync(factory, rows);

		// Act: the judged day is after the newest row.
		using var response = await client.GetAsync(new Uri($"{Path}?date=2026-03-11", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = await ReadAsync(response);
		json["latestOvernightDate"]!.GetValue<string>().ShouldBe("2026-03-09");
	}

	[Fact]
	public async Task GetThrottleWithoutADateShouldTakeTodayInLosAngelesAsync()
	{
		// Arrange: 05:00 UTC on the 11th is still the evening of the 10th in Los Angeles.
		var connection = await postgres.CreateDatabaseAsync();
		var time = new FakeTimeProvider(new DateTimeOffset(2026, 3, 11, 5, 0, 0, TimeSpan.Zero));
		await using var factory = new AutonomicsWebApplicationFactory(connection, time);
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri(Path, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await ReadAsync(response))["date"]!.GetValue<string>().ShouldBe("2026-03-10");
	}

	[Fact]
	public async Task GetThrottleShouldReadAFullBaselineWindowBeforeTheGapAsync()
	{
		// Arrange: 90 steady days ending on Last; with the gap the baseline window is D-87..D-28, so the read must reach that far back.
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		await RollupSeed.AddWellnessAsync(factory, Steady(90));
		await StoreThrottleAsync(factory, new ThrottleSettings { BaselineGapDays = 28 });

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?date=2026-03-10", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = await ReadAsync(response);
		json["hrv"]!["baselineCount"]!.GetValue<int>().ShouldBe(60);
		json["sleep"]!["baselineCount"]!.GetValue<int>().ShouldBe(60);
		json["readiness"]!["baselineCount"]!.GetValue<int>().ShouldBe(60);
	}

	[Fact]
	public async Task GetThrottleShouldLeaveDaysCarryingAnExcludedTagOutOfTheBaselineAsync()
	{
		// Arrange: 90 steady days ending on Last; the first five of the baseline window D-87..D-28 carry illness, which the settings
		// exclude. Day D-3 is illness but outside the window, and D-50 carries travel, which is not excluded.
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		await RollupSeed.AddWellnessAsync(factory, Steady(90));
		await StoreThrottleAsync(factory, new ThrottleSettings { BaselineGapDays = 28, BaselineExcludedTags = [DayTag.Illness] });
		var dayTags = factory.Services.GetRequiredService<IDayTagStore>();
		foreach (var back in new[] { 87, 86, 85, 84, 83, 3 })
		{
			await dayTags.ReplaceAsync(Last.AddDays(-back), [DayTag.Illness], TestContext.Current.CancellationToken);
		}

		await dayTags.ReplaceAsync(Last.AddDays(-50), [DayTag.Travel], TestContext.Current.CancellationToken);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?date=2026-03-10", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = await ReadAsync(response);
		json["hrv"]!["baselineCount"]!.GetValue<int>().ShouldBe(55);
		json["sleep"]!["baselineCount"]!.GetValue<int>().ShouldBe(55);
		json["readiness"]!["baselineCount"]!.GetValue<int>().ShouldBe(55);
		json["hrv"]!["value"]!.GetValue<double>().ShouldBe(60);
	}

	[Fact]
	public async Task DayTagsWrittenBySqlBeforeGetThrottleShouldExcludeThoseDaysFromTheBaselineAsync()
	{
		// passes-at-base: pins existing ThrottleService day_tags reading for SQL-seeded rows (no PUT, no IDayTagStore).
		// Arrange: 90 steady days ending on Last; baseline window D-87..D-28 has five illness days, D-3 is outside it, and D-50 is travel (not excluded).
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		await RollupSeed.AddWellnessAsync(factory, Steady(90));
		await StoreThrottleAsync(factory, new ThrottleSettings { BaselineGapDays = 28, BaselineExcludedTags = [DayTag.Illness] });
		const string sql = """
			INSERT INTO day_tags (date, tag) VALUES
				('2025-12-13', 'illness'),
				('2025-12-14', 'illness'),
				('2025-12-15', 'illness'),
				('2025-12-16', 'illness'),
				('2025-12-17', 'illness'),
				('2026-03-07', 'illness'),
				('2026-01-19', 'travel')
			""";
		await TestSql.ExecuteAsync(connection, sql);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?date=2026-03-10", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = await ReadAsync(response);
		json["hrv"]!["baselineCount"]!.GetValue<int>().ShouldBe(55);
		json["sleep"]!["baselineCount"]!.GetValue<int>().ShouldBe(55);
		json["readiness"]!["baselineCount"]!.GetValue<int>().ShouldBe(55);
		json["hrv"]!["value"]!.GetValue<double>().ShouldBe(60);
	}

	[Fact]
	public async Task AStoredSettingShouldChangeTheVerdictAsync()
	{
		// Arrange: the last day dips from 60 to 55, which stays inside one standard deviation of the baseline.
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		await StoreNoGapAsync(factory);
		var rows = Steady(30);
		rows[^1].HrvLastNightMs = 55;
		await RollupSeed.AddWellnessAsync(factory, rows);
		var before = await ReadAsync(await client.GetAsync(new Uri($"{Path}?date=2026-03-10", UriKind.Relative), TestContext.Current.CancellationToken));
		var settings = factory.Services.GetRequiredService<ISettingsStore>();
		var current = await settings.GetAsync(TestContext.Current.CancellationToken);
		await settings.ReplaceAsync(new SettingsDto { Throttle = new ThrottleSettings { HrvSdMultiplier = 0, BaselineGapDays = 0 }, RunClassification = current.RunClassification, Targets = current.Targets }, TestContext.Current.CancellationToken);

		// Act
		var after = await ReadAsync(await client.GetAsync(new Uri($"{Path}?date=2026-03-10", UriKind.Relative), TestContext.Current.CancellationToken));

		// Assert
		before["hrv"]!["verdict"]!.GetValue<string>().ShouldBe("clear");
		before["condition"]!.GetValue<string>().ShouldBe("green");
		after["hrv"]!["verdict"]!.GetValue<string>().ShouldBe("fired");
		after["condition"]!.GetValue<string>().ShouldBe("red");
	}

	[Theory]
	[InlineData("history", "to=2026-03-10", "from")]
	[InlineData("history", "from=2026-03-10", "to")]
	[InlineData("history", "from=2026-03-10&to=2026-03-09", "to")]
	[InlineData("history", "from=2026-03-1&to=2026-03-09", "from")]
	[InlineData("history", "from=2000-01-01&to=2026-03-09", "to")]
	[InlineData("", "date=tomorrow", "date")]
	[InlineData("", "date=1899-12-31", "date")]
	[InlineData("", "date=2201-01-01", "date")]
	[InlineData("history", "from=1899-12-31&to=1900-01-02", "from")]
	[InlineData("history", "from=2200-12-30&to=2201-01-02", "to")]
	public async Task GetThrottleWithABadRangeShouldAnswer400Async(string route, string query, string field)
	{
		// Arrange
		await using var factory = new AutonomicsWebApplicationFactory();
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}/{route}?{query}".Replace("/?", "?", StringComparison.Ordinal), UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
		response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
		(await ReadAsync(response))["errors"]!.AsObject().ContainsKey(field).ShouldBeTrue();
	}

	[Theory]
	[InlineData("?date=2026-03-10")]
	[InlineData("/history?from=2026-03-01&to=2026-03-10")]
	public async Task GetThrottleWithoutADatabaseShouldAnswer503Async(string suffix)
	{
		// Arrange
		await using var factory = AutonomicsWebApplicationFactory.WithoutDatabase();
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri(Path + suffix, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
	}

	/// <summary>Stores the settings with the given throttle options, keeping the current run classification and targets.</summary>
	private static async Task StoreThrottleAsync(AutonomicsWebApplicationFactory factory, ThrottleSettings throttle)
	{
		var settings = factory.Services.GetRequiredService<ISettingsStore>();
		var current = await settings.GetAsync(TestContext.Current.CancellationToken);
		await settings.ReplaceAsync(new SettingsDto { Throttle = throttle, RunClassification = current.RunClassification, Targets = current.Targets }, TestContext.Current.CancellationToken);
	}

	/// <summary>Stores the defaults with the baseline gap at 0, so these tests keep today's rule of a baseline ending on the judged day.</summary>
	private static Task StoreNoGapAsync(AutonomicsWebApplicationFactory factory) =>
		StoreThrottleAsync(factory, new ThrottleSettings { BaselineGapDays = 0 });

	/// <summary>Stores a single block over the settings, keeping everything else that is stored.</summary>
	private static async Task SeedCalendarAsync(AutonomicsWebApplicationFactory factory, DateOnly start, DateOnly end, DateOnly? retest)
	{
		var store = factory.Services.GetRequiredService<ISettingsStore>();
		var current = await store.GetAsync(TestContext.Current.CancellationToken);
		var calendar = new TrainingCalendarSettings { Blocks = [new TrainingBlockSetting { Name = "Deload block", StartDate = start, EndDate = end, RetestDate = retest }] };
		var replacement = new SettingsDto { Throttle = current.Throttle, RunClassification = current.RunClassification, Targets = current.Targets, Strength = current.Strength, TrainingCalendar = calendar };
		await store.ReplaceAsync(replacement, TestContext.Current.CancellationToken);
	}

	/// <summary>Consecutive days ending on <see cref="Last"/>, every cell flat: HRV 60 (BALANCED), sleep 70, readiness 80.</summary>
	private static DailyWellnessEntity[] Steady(int count) =>
		[.. Enumerable.Range(0, count).Select(i =>
		{
			var row = RollupSeed.Day(Last.AddDays(i + 1 - count));
			row.HrvLastNightMs = 60;
			row.HrvStatus = "BALANCED";
			row.SleepScore = 70;
			row.ReadinessScore = 80;
			return row;
		})];

	private static async Task<JsonNode> ReadAsync(HttpResponseMessage response) =>
		JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;

	private static HttpClient CreateClient(AutonomicsWebApplicationFactory factory) =>
		factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
}
