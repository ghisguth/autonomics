using System.Net;
using System.Text.Json.Nodes;

using Autonomics.Models;
using Autonomics.Storage;
using Autonomics.Storage.Entities;
using Autonomics.Testing;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

public sealed class WeeklyComponentTests(PostgresFixture postgres)
{
	private const string Path = "/autonomics/api/weekly";

	private static readonly DateOnly Monday = new(2026, 12, 7);

	[Fact]
	public async Task GetWeeklyShouldScoreAdherenceAgainstTheStoredTemplateAndLeaveTheCurrentWeekInProgressAsync()
	{
		// Arrange: a stored template without a quality slot and a 3-strength minimum; today is Wednesday 2026-12-16.
		var connection = await postgres.CreateDatabaseAsync();
		var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 16, 10, 0, 0, TimeSpan.Zero));
		await using var factory = new AutonomicsWebApplicationFactory(connection, time);
		using var client = CreateClient(factory);
		var contexts = factory.Services.GetRequiredService<IDbContextFactory<AutonomicsDbContext>>();
		await using (var context = await contexts.CreateDbContextAsync(TestContext.Current.CancellationToken))
		{
			var row = await context.AppSettings.SingleOrDefaultAsync(TestContext.Current.CancellationToken);
			if (row is null)
			{
				context.AppSettings.Add(new AppSettingsEntity { Throttle = "{}", RunClassification = "{}", Targets = """{"plannedQualityRunsPerWeek":0,"plannedLongRunsPerWeek":1,"plannedStrengthSessionsMin":3,"plannedStrengthSessionsPerWeek":3}""", Strength = "{}", TrainingCalendar = "{}" });
			}
			else
			{
				row.Targets = """{"plannedQualityRunsPerWeek":0,"plannedLongRunsPerWeek":1,"plannedStrengthSessionsMin":3,"plannedStrengthSessionsPerWeek":3}""";
			}

			await context.SaveChangesAsync(TestContext.Current.CancellationToken);
		}

		await RollupSeed.AddActivitiesAsync(
			factory,
			RollupSeed.Activity(Monday.AddDays(2), "running", "threshold"),
			RollupSeed.Activity(Monday, "strength_training"),
			RollupSeed.Activity(Monday.AddDays(3), "strength_training"));

		// Act: the full past week and the week that contains today.
		using var response = await client.GetAsync(new Uri($"{Path}?from=2026-12-07&to=2026-12-20", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
		var weeks = json["weeks"]!.AsArray();
		weeks.Count.ShouldBe(2);
		var adherence = weeks[0]!["adherence"];
		adherence.ShouldNotBeNull();
		(adherence!["qualityRuns"]!.GetValue<int>(), adherence["plannedQualityRuns"]!.GetValue<int>(), adherence["longRuns"]!.GetValue<int>()).ShouldBe((1, 0, 0));
		(adherence["strengthSessions"]!.GetValue<int>(), adherence["plannedStrengthMin"]!.GetValue<int>(), adherence["slotsMet"]!.GetValue<int>(), adherence["slotsTotal"]!.GetValue<int>()).ShouldBe((2, 3, 0, 2));
		weeks[1]!["adherence"].ShouldBeNull();
	}

	[Fact]
	public async Task GetWeeklyShouldJudgeLongRunsByTheStoredZ2CeilingsAsync()
	{
		// Arrange: a stored 100 bpm ceiling; the week holds one long Z2 run at 120 bpm — compliant by default, not by the user's own limit.
		var connection = await postgres.CreateDatabaseAsync();
		var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.Zero));
		await using var factory = new AutonomicsWebApplicationFactory(connection, time);
		using var client = CreateClient(factory);
		var contexts = factory.Services.GetRequiredService<IDbContextFactory<AutonomicsDbContext>>();
		await using (var context = await contexts.CreateDbContextAsync(TestContext.Current.CancellationToken))
		{
			var row = await context.AppSettings.SingleOrDefaultAsync(TestContext.Current.CancellationToken);
			if (row is null)
			{
				context.AppSettings.Add(new AppSettingsEntity { Throttle = "{}", RunClassification = """{"z2MaxAvgHrBpm":100}""", Targets = "{}", Strength = "{}", TrainingCalendar = "{}" });
			}
			else
			{
				row.RunClassification = """{"z2MaxAvgHrBpm":100}""";
			}

			await context.SaveChangesAsync(TestContext.Current.CancellationToken);
		}

		var longRun = RollupSeed.Activity(Monday.AddDays(1), "running", "longZ2");
		longRun.DistanceM = 20000;
		longRun.AvgHrBpm = 120;
		await RollupSeed.AddActivitiesAsync(factory, longRun);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?from=2026-12-07&to=2026-12-13", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert: the run counts as a long run but not as compliant, so the long slot misses.
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
		var adherence = json["weeks"]!.AsArray().ShouldHaveSingleItem()!["adherence"]!.ShouldNotBeNull();
		(adherence["longRuns"]!.GetValue<int>(), adherence["compliantLongRuns"]!.GetValue<int>(), adherence["slotsMet"]!.GetValue<int>(), adherence["slotsTotal"]!.GetValue<int>()).ShouldBe((1, 0, 0, 3));
	}

	[Fact]
	public async Task GetWeeklyShouldClipWeeksToTheRangeAndIncludeBothEndsAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var sunday = RollupSeed.Day(Monday.AddDays(-1));
		sunday.Steps = 111;
		var wednesday = RollupSeed.Day(Monday.AddDays(2));
		wednesday.Steps = 1000;
		wednesday.Vo2Max = 50.6m;
		wednesday.RestingHrBpm = 45;
		var friday = RollupSeed.Day(Monday.AddDays(4));
		friday.Steps = 2000;
		friday.RestingHrBpm = 46;
		var nextMonday = RollupSeed.Day(Monday.AddDays(7));
		nextMonday.Steps = 5;
		await RollupSeed.AddWellnessAsync(factory, sunday, wednesday, friday, nextMonday);
		var run = RollupSeed.Activity(Monday.AddDays(2), "trail_running", "trail");
		run.DistanceM = 12340;
		run.DurationS = 4000;
		run.TrainingLoad = 90.5m;
		var outside = RollupSeed.Activity(Monday.AddDays(5), "running", "other");
		await RollupSeed.AddActivitiesAsync(factory, run, outside);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?from=2026-12-09&to=2026-12-11", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
		json["from"]!.GetValue<string>().ShouldBe("2026-12-09");
		var week = json["weeks"]!.AsArray().ShouldHaveSingleItem()!;
		week["weekStart"]!.GetValue<string>().ShouldBe("2026-12-07");
		week["from"]!.GetValue<string>().ShouldBe("2026-12-09");
		week["to"]!.GetValue<string>().ShouldBe("2026-12-11");
		(week["days"]!.GetValue<int>(), week["daysWithData"]!.GetValue<int>()).ShouldBe((3, 2));
		week["wellness"]!["steps"]!.GetValue<decimal>().ShouldBe(3000m);
		week["wellness"]!["restingHrBpm"]!.GetValue<decimal>().ShouldBe(45.5m);
		week["wellness"]!["vo2Max"]!.GetValue<decimal>().ShouldBe(50.6m);
		week["wellness"]!["sleepS"].ShouldBeNull();
		week["training"]!["runSessions"]!.GetValue<int>().ShouldBe(1);
		week["training"]!["runDistanceKm"]!.GetValue<decimal>().ShouldBe(12.34m);
		week["training"]!["runTimeS"]!.GetValue<decimal>().ShouldBe(4000m);
		week["training"]!["totalLoad"]!.GetValue<decimal>().ShouldBe(90.5m);
		week["training"]!["swimDistanceM"]!.GetValue<decimal>().ShouldBe(0m);
	}

	[Fact]
	public async Task GetWeeklyShouldListEveryMondayAndTakeTheBodyLastByReadingTimeThenSeqAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var first = RollupSeed.Body(Monday, 8, 0);
		first.WeightKg = 80.0m;
		first.BodyFatPercent = 20.0m;
		var second = RollupSeed.Body(Monday, 8, 1);
		second.WeightKg = 79.0m;
		var tape = RollupSeed.Body(Monday.AddDays(1), 7, 0, "tape");
		tape.WaistCm = 90.5m;
		var nextWeek = RollupSeed.Body(Monday.AddDays(8), 8, 0);
		nextWeek.WeightKg = 70.0m;
		await RollupSeed.AddBodyAsync(factory, nextWeek, tape, second, first);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?from=2026-12-07&to=2026-12-27", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
		var weeks = json["weeks"]!.AsArray();
		weeks.Select(w => w!["weekStart"]!.GetValue<string>()).ShouldBe(["2026-12-07", "2026-12-14", "2026-12-21"]);
		var body = weeks[0]!["body"]!;
		body["weightKg"]!.GetValue<decimal>().ShouldBe(79.0m);
		body["bodyFatPercent"]!.GetValue<decimal>().ShouldBe(20.0m);
		body["waistCm"]!.GetValue<decimal>().ShouldBe(90.5m);
		body["bmi"].ShouldBeNull();
		weeks[1]!["body"]!["weightKg"]!.GetValue<decimal>().ShouldBe(70.0m);
		weeks[2]!["body"]!["weightKg"].ShouldBeNull();
		weeks[2]!["daysWithData"]!.GetValue<int>().ShouldBe(0);
	}

	[Theory]
	[InlineData("", "from")]
	[InlineData("?from=2026-12-07", "to")]
	[InlineData("?from=07.12.2026&to=2026-12-09", "from")]
	[InlineData("?from=2026-12-09&to=2026-12-07", "to")]
	public async Task GetWeeklyShouldRefuseAMissingBadOrReversedRangeAsync(string query, string field)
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
	public async Task GetWeeklyWithoutADatabaseShouldAnswer503Async()
	{
		// Arrange
		await using var factory = AutonomicsWebApplicationFactory.WithoutDatabase();
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?from=2026-12-07&to=2026-12-09", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
	}

	[Fact]
	public async Task GetWeeklyShouldReadEveryColumnIntoItsOwnMemberAsync()
	{
		// Arrange: a distinct whole value per column, set by property name, so a swapped store mapping shows
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var wellness = RollupSeed.Day(Monday);
		var wellnessNames = typeof(WeeklyWellnessDto).GetProperties().Select(p => p.Name).ToList();
		SetDistinct(wellness, wellnessNames);
		var body = RollupSeed.Body(Monday, 8, 0);
		var bodyNames = typeof(WeeklyBodyDto).GetProperties().Select(p => p.Name).ToList();
		SetDistinct(body, bodyNames);
		await RollupSeed.AddWellnessAsync(factory, wellness);
		await RollupSeed.AddBodyAsync(factory, body);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?from=2026-12-07&to=2026-12-07", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		var week = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!["weeks"]![0]!;
		for (var i = 0; i < wellnessNames.Count; i++)
		{
			week["wellness"]![char.ToLowerInvariant(wellnessNames[i][0]) + wellnessNames[i][1..]]!.GetValue<decimal>().ShouldBe((i + 1) * 3m, wellnessNames[i]);
		}

		for (var i = 0; i < bodyNames.Count; i++)
		{
			week["body"]![char.ToLowerInvariant(bodyNames[i][0]) + bodyNames[i][1..]]!.GetValue<decimal>().ShouldBe((i + 1) * 3m, bodyNames[i]);
		}
	}

	[Fact]
	public async Task GetWeeklyShouldAnswerARangeAtTheEndOfTheCalendarAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?from=9999-12-27&to=9999-12-31", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
	}

	[Fact]
	public async Task GetWeeklyShouldReadTheRangeRunsSoALongZ2RunReachesTheDigestAsync()
	{
		// Arrange: one long-Z2 run in the last full week and two matched ones in the baseline weeks
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		await RollupSeed.AddActivitiesAsync(
			factory,
			LongZ2Run(new DateOnly(2026, 12, 8), 21000, 2.2m, 126),
			LongZ2Run(new DateOnly(2026, 11, 24), 20500, 2.17m, 130),
			LongZ2Run(new DateOnly(2026, 11, 17), 21500, 2.15m, 132));

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?from=2026-11-02&to=2026-12-13", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
		json["digestWeekStart"]!.GetValue<string>().ShouldBe("2026-12-07");
		var observation = json["digest"]!.AsArray().ShouldHaveSingleItem()!;
		observation["topic"]!.GetValue<string>().ShouldBe("longRun");
		observation["value"]!.GetValue<decimal>().ShouldBe(1.048m);
		observation["baseline"]!.GetValue<decimal>().ShouldBe(0.989m);
	}

	[Theory]
	[InlineData("2016-11-29", "2026-12-07", HttpStatusCode.BadRequest)]
	[InlineData("2016-11-30", "2026-12-07", HttpStatusCode.OK)]
	public async Task GetWeeklyShouldRefuseARangeOfMoreThan3660DaysAsync(string from, string to, HttpStatusCode expected)
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?from={from}&to={to}", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(expected);
	}

	private static ActivityEntity LongZ2Run(DateOnly date, decimal distanceM, decimal avgSpeedMps, int avgHrBpm)
	{
		var run = RollupSeed.Activity(date, "running", "longZ2");
		run.DistanceM = distanceM;
		run.AvgSpeedMps = avgSpeedMps;
		run.AvgHrBpm = avgHrBpm;
		return run;
	}

	private static void SetDistinct(object entity, List<string> names)
	{
		for (var i = 0; i < names.Count; i++)
		{
			var property = entity.GetType().GetProperty(names[i])!;
			var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
			property.SetValue(entity, Convert.ChangeType((i + 1) * 3, type, System.Globalization.CultureInfo.InvariantCulture));
		}
	}

	private static HttpClient CreateClient(AutonomicsWebApplicationFactory factory) =>
		factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
}
