using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

using Autonomics.Models;
using Autonomics.Storage;
using Autonomics.Storage.Entities;
using Autonomics.Testing;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Npgsql;

using Shouldly;

using Xunit;

using static Autonomics.ComponentTests.RawSeed;

namespace Autonomics.ComponentTests;

public sealed class SettingsComponentTests(PostgresFixture postgres)
{
	private const string SettingsPath = "/autonomics/api/settings";
	private const string HrZonesPath = "/autonomics/api/settings/hr-zones";

	private const string ProjectedAtSql = "SELECT to_char(projected_at AT TIME ZONE 'UTC', 'YYYY-MM-DD\"T\"HH24:MI:SS.US\"0Z\"') FROM activities WHERE activity_id = 90000000010";
	private const string ZonesSql = "SELECT concat_ws(',', z1_s, z2_s, z3_s, z4_s, z5_s) FROM activities WHERE activity_id = 90000000010";
	private const long RunId = 90000000010;
	private const long SecondRunId = 90000000011;

	private static readonly string[] DefaultRuleNames = ["Sprint", "VO2 max", "Intervals", "Threshold", "Long run (named)", "Base / recovery", "Long run (>= 18 km)", "Trail run"];

	private static readonly (string Key, double Value)[] DefaultThrottle =
	[
		("minimumSignals", 2),
		("baselineDays", 60),
		("baselineGapDays", 28),
		("minimumBaselineDays", 21),
		("hrvAverageDays", 7),
		("hrvSdMultiplier", 1),
		("hrvStatusDays", 5),
		("hrvStatusMinimumDays", 3),
		("sleepAverageDays", 3),
		("sleepFloorPercentile", 20),
		("readinessAverageDays", 3),
		("readinessFloorPercentile", 20),
		("shortSleepHours", 5),
		("shortSleepNights", 2),
		("hrvFallingDays", 5),
		("hrvFallingSdMultiplier", 0.5),
	];

	private static readonly string[] FloorKeys = ["z1Floor", "z2Floor", "z3Floor", "z4Floor", "z5Floor"];

	private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));

	[Fact]
	public async Task GetSettingsOnAnEmptyDatabaseShouldReturnTheDefaultsAsync()
	{
		// Arrange
		await using var factory = new AutonomicsWebApplicationFactory();
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri(SettingsPath, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = await ReadAsync(response);
		var throttle = json["throttle"]!.AsObject();
		NumericThrottle(throttle).ShouldBe(DefaultThrottle);
		throttle["baselineExcludedTags"]!.AsArray().ShouldBeEmpty();
		throttle["hrvIntervalsFloorMs"].ShouldBeNull();
		json["runClassification"]!["rules"]!.AsArray().Select(r => r!["name"]!.GetValue<string>()).ShouldBe(DefaultRuleNames);
		var targets = json["targets"]!.AsObject();
		targets.ContainsKey("weightMinKg").ShouldBeTrue();
		targets["weightMinKg"].ShouldBeNull();
		targets["weightMaxKg"].ShouldBeNull();
		targets["leanMassFloorKg"].ShouldBeNull();
		json.ContainsKey("updatedAt").ShouldBeTrue();
		json["updatedAt"].ShouldBeNull();
		json["trainingCalendar"]!["blocks"]!.AsArray().ShouldBeEmpty();
	}

	[Fact]
	public async Task PutSettingsShouldRoundTripTheTrainingCalendarAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var body = ValidSettings();
		body["trainingCalendar"] = new JsonObject
		{
			["blocks"] = new JsonArray(
				new JsonObject { ["name"] = "Spring base", ["startDate"] = "2026-03-02", ["endDate"] = "2026-04-26", ["retestDate"] = "2026-04-12", ["waveWeeks"] = new JsonArray("build", "deload") }),
		};

		// Act
		using var put = await SendPutAsync(client, SettingsPath, body);
		using var get = await client.GetAsync(new Uri(SettingsPath, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		put.StatusCode.ShouldBe(HttpStatusCode.OK);
		get.StatusCode.ShouldBe(HttpStatusCode.OK);
		var stored = (await ReadAsync(put))["trainingCalendar"]!;
		var block = stored["blocks"]!.AsArray().Single()!;
		block["name"]!.GetValue<string>().ShouldBe("Spring base");
		block["retestDate"]!.GetValue<string>().ShouldBe("2026-04-12");
		block["waveWeeks"]!.AsArray().Select(w => w!.GetValue<string>()).ShouldBe(["build", "deload"]);
		(await ReadAsync(get))["trainingCalendar"]!.ToJsonString().ShouldBe(stored.ToJsonString());
	}

	[Fact]
	public async Task PutSettingsShouldRejectOverlappingBlocksNamingTheFieldAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var body = ValidSettings();
		body["trainingCalendar"] = new JsonObject
		{
			["blocks"] = new JsonArray(
				new JsonObject { ["name"] = "First", ["startDate"] = "2026-03-02", ["endDate"] = "2026-03-31" },
				new JsonObject { ["name"] = "Second", ["startDate"] = "2026-03-15", ["endDate"] = "2026-04-11" }),
		};

		// Act
		using var put = await SendPutAsync(client, SettingsPath, body);

		// Assert
		put.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
		var errors = (await ReadAsync(put))["errors"]!.AsObject();
		errors.ContainsKey("trainingCalendar.blocks[1].startDate").ShouldBeTrue();
	}

	[Fact]
	public async Task PutSettingsShouldReplaceEverythingAndStampUpdatedAtAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var body = ValidSettings();

		// Act
		using var put = await SendPutAsync(client, SettingsPath, body);
		using var get = await client.GetAsync(new Uri(SettingsPath, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		put.StatusCode.ShouldBe(HttpStatusCode.OK);
		get.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = await ReadAsync(get);
		json["throttle"]!["minimumSignals"]!.GetValue<int>().ShouldBe(3);
		json["targets"]!["weightMinKg"]!.GetValue<double>().ShouldBe(70);
		json["targets"]!["weightMaxKg"]!.GetValue<double>().ShouldBe(80);
		var rule = json["runClassification"]!["rules"]!.AsArray().Single()!;
		rule["name"]!.GetValue<string>().ShouldBe("Long run");
		rule["workoutType"]!.GetValue<string>().ShouldBe("longZ2");
		rule["zone"]!.GetValue<int>().ShouldBe(2);
		rule["minZoneS"]!.GetValue<int>().ShouldBe(1800);
		rule["namePattern"]!.GetValue<string>().ShouldBe("^long");
		json["updatedAt"].ShouldNotBeNull();
	}

	[Fact]
	public async Task GetSettingsShouldTakeTheCodeDefaultForEveryMissingKeyAsync()
	{
		// Arrange
		await using var factory = new AutonomicsWebApplicationFactory();
		using var client = CreateClient(factory);
		var contexts = factory.Services.GetRequiredService<IDbContextFactory<AutonomicsDbContext>>();
		await using (var context = await contexts.CreateDbContextAsync(TestContext.Current.CancellationToken))
		{
			context.AppSettings.Add(new AppSettingsEntity { Throttle = "{}", RunClassification = "{}", Targets = """{"weightMinKg":70}""", Strength = "{}", TrainingCalendar = "{}" });
			await context.SaveChangesAsync(TestContext.Current.CancellationToken);
		}

		// Act
		using var response = await client.GetAsync(new Uri(SettingsPath, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		var json = await ReadAsync(response);
		var defaults = json["throttle"]!.AsObject();
		NumericThrottle(defaults).ShouldBe(DefaultThrottle);
		defaults["baselineExcludedTags"]!.AsArray().ShouldBeEmpty();
		defaults["hrvIntervalsFloorMs"].ShouldBeNull();
		json["runClassification"]!["rules"]!.AsArray().Select(r => r!["name"]!.GetValue<string>()).ShouldBe(DefaultRuleNames);
		json["targets"]!["weightMinKg"]!.GetValue<double>().ShouldBe(70);
		json["targets"]!["weightMaxKg"].ShouldBeNull();
		json["updatedAt"].ShouldBeNull();
	}

	[Fact]
	public async Task PutSettingsShouldStoreTheSectionsUnderTheWireKeysAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);

		// Act
		using var put = await SendPutAsync(client, SettingsPath, ValidSettings());

		// Assert
		put.StatusCode.ShouldBe(HttpStatusCode.OK);
		var contexts = factory.Services.GetRequiredService<IDbContextFactory<AutonomicsDbContext>>();
		await using var context = await contexts.CreateDbContextAsync(TestContext.Current.CancellationToken);
		var row = await context.AppSettings.SingleAsync(TestContext.Current.CancellationToken);
		row.Id.ShouldBe(1);

		// jsonb reorders keys and spaces the text, so the stored throttle is compared key by key, not as raw text.
		var expectedThrottle = DefaultThrottle.Select(p => p.Key == "minimumSignals" ? (p.Key, Value: 3.0) : p).OrderBy(p => p.Key, StringComparer.Ordinal);
		var stored = JsonNode.Parse(row.Throttle)!.AsObject();
		NumericThrottle(stored).OrderBy(p => p.Key, StringComparer.Ordinal).ShouldBe(expectedThrottle);
		stored["baselineExcludedTags"]!.AsArray().ShouldBeEmpty();
		JsonNode.Parse(row.Targets)!["leanMassFloorKg"]!.GetValue<double>().ShouldBe(55);
		JsonNode.Parse(row.RunClassification)!["rules"]![0]!["workoutType"]!.GetValue<string>().ShouldBe("longZ2");
		row.UpdatedAt.ShouldNotBeNull();
	}

	[Fact]
	public async Task PutSettingsTwiceShouldKeepOnlyTheLastBodyAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		using var first = await SendPutAsync(client, SettingsPath, ValidSettings());
		var second = new JsonObject { ["throttle"] = new JsonObject { ["minimumSignals"] = 1 } };

		// Act
		using var put = await SendPutAsync(client, SettingsPath, second);
		using var get = await client.GetAsync(new Uri(SettingsPath, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		first.StatusCode.ShouldBe(HttpStatusCode.OK);
		put.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = await ReadAsync(get);
		json["throttle"]!["minimumSignals"]!.GetValue<int>().ShouldBe(1);
		json["runClassification"]!["rules"]!.AsArray().Select(r => r!["name"]!.GetValue<string>()).ShouldBe(DefaultRuleNames);
		json["targets"]!["weightMinKg"].ShouldBeNull();
	}

	[Fact]
	public async Task PutSettingsShouldKeepRouteRulesWhenASaveDoesNotTouchThemAsync()
	{
		// Arrange: save two route rules, then save again with the routes as loaded and only a changed throttle field.
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var body = ValidSettings();
		((JsonObject)body["runClassification"]!)["routes"] = RouteRules();
		using var first = await SendPutAsync(client, SettingsPath, body);
		first.StatusCode.ShouldBe(HttpStatusCode.OK);

		// Act
		using var get = await client.GetAsync(new Uri(SettingsPath, UriKind.Relative), TestContext.Current.CancellationToken);
		var loaded = await ReadAsync(get);
		loaded["throttle"]!["minimumSignals"] = 2;
		using var put = await SendPutAsync(client, SettingsPath, loaded);
		using var after = await client.GetAsync(new Uri(SettingsPath, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		put.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = await ReadAsync(after);
		json["throttle"]!["minimumSignals"]!.GetValue<int>().ShouldBe(2);
		var routes = json["runClassification"]!["routes"]!.AsArray();
		routes.Count.ShouldBe(2);
		routes[0]!["name"]!.GetValue<string>().ShouldBe("River bend");
		routes[0]!["namePattern"]!.GetValue<string>().ShouldBe(@"(?i)\briver\b");
		routes[0]!["minElevationGainM"]!.GetValue<double>().ShouldBe(0);
		routes[0]!["maxElevationGainM"]!.GetValue<double>().ShouldBe(50);
		routes[1]!["name"]!.GetValue<string>().ShouldBe("Hills");
		routes[1]!["namePattern"].ShouldBeNull();
	}

	[Theory]
	[InlineData("""{"name":"River","namePattern":"["}""", "runClassification.routes[0].namePattern")]
	[InlineData("""{"name":"  ","namePattern":null}""", "runClassification.routes[0].name")]
	[InlineData("""{"name":"River","minElevationGainM":200,"maxElevationGainM":50}""", "runClassification.routes[0].minElevationGainM")]
	[InlineData("null", "runClassification.routes[0]")]
	public async Task PutSettingsShouldRejectBrokenRouteRulesAsync(string route, string field)
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var body = ValidSettings();
		((JsonObject)body["runClassification"]!)["routes"] = new JsonArray(JsonNode.Parse(route));

		// Act
		using var put = await SendPutAsync(client, SettingsPath, body);

		// Assert
		put.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
		var errors = (await ReadAsync(put))["errors"]!.AsObject();
		errors.ContainsKey(field).ShouldBeTrue();
	}

	[Fact]
	public async Task PreChangeThrottleJsonShouldReadShortSleepDefaultsAndServeThrottleAsync()
	{
		// Arrange: store the exact 11-key pre-change throttle JSON without shortSleepHours, shortSleepNights or the HRV-falling keys.
		await using var factory = new AutonomicsWebApplicationFactory();
		using var client = CreateClient(factory);
		var contexts = factory.Services.GetRequiredService<IDbContextFactory<AutonomicsDbContext>>();
		await using (var context = await contexts.CreateDbContextAsync(TestContext.Current.CancellationToken))
		{
			context.AppSettings.Add(new AppSettingsEntity
			{
				Throttle = """{"minimumSignals":3,"baselineDays":60,"minimumBaselineDays":21,"hrvAverageDays":7,"hrvSdMultiplier":1,"hrvStatusDays":5,"hrvStatusMinimumDays":3,"sleepAverageDays":3,"sleepFloorPercentile":20,"readinessAverageDays":3,"readinessFloorPercentile":20}""",
				RunClassification = "{}",
				Targets = "{}",
				Strength = "{}",
				TrainingCalendar = "{}",
			});
			await context.SaveChangesAsync(TestContext.Current.CancellationToken);
		}

		// Act
		using var settings = await client.GetAsync(new Uri(SettingsPath, UriKind.Relative), TestContext.Current.CancellationToken);
		using var throttle = await client.GetAsync(new Uri("/autonomics/api/throttle?date=2026-03-10", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		settings.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = await ReadAsync(settings);
		json["throttle"]!["shortSleepHours"]!.GetValue<double>().ShouldBe(5);
		json["throttle"]!["shortSleepNights"]!.GetValue<int>().ShouldBe(2);
		json["throttle"]!["hrvFallingDays"]!.GetValue<int>().ShouldBe(5);
		json["throttle"]!["hrvFallingSdMultiplier"]!.GetValue<double>().ShouldBe(0.5);
		json["throttle"]!["hrvIntervalsFloorMs"].ShouldBeNull();
		throttle.StatusCode.ShouldBe(HttpStatusCode.OK);
	}

	[Theory]
	[InlineData("minimumSignals0")]
	[InlineData("minimumSignals4")]
	[InlineData("weightMinAboveMax")]
	[InlineData("badPattern")]
	[InlineData("zoneWithoutSeconds")]
	[InlineData("zoneOutOfRange")]
	[InlineData("duplicateName")]
	[InlineData("distanceRange")]
	[InlineData("durationRange")]
	[InlineData("elevationRange")]
	[InlineData("workoutTypeNumber")]
	[InlineData("workoutTypeInRange")]
	[InlineData("nullRule")]
	[InlineData("throttle:baselineDays=6,minimumBaselineDays=6,hrvAverageDays=6")]
	[InlineData("throttle:baselineDays=366")]
	[InlineData("throttle:baselineGapDays=-1")]
	[InlineData("throttle:baselineGapDays=366")]
	[InlineData("throttle:minimumBaselineDays=1")]
	[InlineData("throttle:minimumBaselineDays=61")]
	[InlineData("throttle:hrvAverageDays=0")]
	[InlineData("throttle:hrvAverageDays=61")]
	[InlineData("throttle:hrvStatusDays=0")]
	[InlineData("throttle:hrvStatusDays=61")]
	[InlineData("throttle:hrvStatusMinimumDays=0")]
	[InlineData("throttle:hrvStatusMinimumDays=6")]
	[InlineData("throttle:sleepAverageDays=0")]
	[InlineData("throttle:sleepAverageDays=61")]
	[InlineData("throttle:readinessAverageDays=0")]
	[InlineData("throttle:readinessAverageDays=61")]
	[InlineData("throttle:hrvSdMultiplier=-0.5")]
	[InlineData("throttle:hrvSdMultiplier=5.5")]
	[InlineData("throttle:sleepFloorPercentile=0")]
	[InlineData("throttle:sleepFloorPercentile=100")]
	[InlineData("throttle:readinessFloorPercentile=0")]
	[InlineData("throttle:readinessFloorPercentile=100")]
	[InlineData("throttle:shortSleepHours=1.9")]
	[InlineData("throttle:shortSleepHours=10.5")]
	[InlineData("throttle:shortSleepNights=0")]
	[InlineData("throttle:shortSleepNights=8")]
	[InlineData("throttle:hrvFallingDays=0")]
	[InlineData("throttle:hrvFallingDays=31")]
	[InlineData("throttle:hrvFallingSdMultiplier=-0.5")]
	[InlineData("throttle:hrvFallingSdMultiplier=5.5")]
	[InlineData("throttle:hrvIntervalsFloorMs=0.5")]
	[InlineData("throttle:hrvIntervalsFloorMs=300.5")]
	public async Task PutSettingsShouldRejectInvalidBodiesAsync(string defect)
	{
		// Arrange
		await using var factory = new AutonomicsWebApplicationFactory();
		using var client = CreateClient(factory);
		var body = Defective(defect);

		// Act
		using var response = await SendPutAsync(client, SettingsPath, body);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
		response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
		using var get = await client.GetAsync(new Uri(SettingsPath, UriKind.Relative), TestContext.Current.CancellationToken);
		(await ReadAsync(get))["updatedAt"].ShouldBeNull();
	}

	[Theory]
	[InlineData("baselineDays", 7)]
	[InlineData("baselineDays", 365)]
	[InlineData("baselineGapDays", 0)]
	[InlineData("baselineGapDays", 365)]
	[InlineData("minimumBaselineDays", 2)]
	[InlineData("hrvStatusMinimumDays", 5)]
	[InlineData("hrvSdMultiplier", 0)]
	[InlineData("hrvSdMultiplier", 5)]
	[InlineData("sleepFloorPercentile", 0.5)]
	[InlineData("readinessFloorPercentile", 99.5)]
	[InlineData("shortSleepHours", 2)]
	[InlineData("shortSleepHours", 10)]
	[InlineData("shortSleepNights", 1)]
	[InlineData("shortSleepNights", 7)]
	[InlineData("hrvFallingDays", 1)]
	[InlineData("hrvFallingDays", 30)]
	[InlineData("hrvFallingSdMultiplier", 0)]
	[InlineData("hrvFallingSdMultiplier", 5)]
	[InlineData("hrvIntervalsFloorMs", 1)]
	[InlineData("hrvIntervalsFloorMs", 300)]
	public async Task PutSettingsShouldAcceptTheBoundsOfTheThrottleRulesAsync(string key, double value)
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var body = ValidSettings();
		body["throttle"]![key] = value;
		if (key == "baselineDays" && value < 21)
		{
			// The default minimumBaselineDays (21) would no longer fit in the baseline.
			body["throttle"]!["minimumBaselineDays"] = value;
		}

		// Act
		using var response = await SendPutAsync(client, SettingsPath, body);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
	}

	[Fact]
	public async Task PutSettingsShouldStoreTheBaselineExcludedTagsAsSentAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var body = ValidSettings();
		body["throttle"]!["baselineExcludedTags"] = new JsonArray("travel", "illness");

		// Act
		using var put = await SendPutAsync(client, SettingsPath, body);
		using var get = await client.GetAsync(new Uri(SettingsPath, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		put.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = await ReadAsync(get);
		json["throttle"]!["baselineExcludedTags"]!.AsArray().Select(tag => tag!.GetValue<string>()).ShouldBe(["travel", "illness"]);
	}

	[Theory]
	[InlineData("[\"illness\",\"illness\"]", "Must not list a tag twice.")]
	[InlineData("[9]", null)]
	[InlineData("[0]", null)]
	[InlineData("[\"flu\"]", null)]
	[InlineData("null", "The BaselineExcludedTags field is required.")]
	public async Task PutSettingsShouldRejectABadBaselineExcludedTagsListAsync(string tagsJson, string? message)
	{
		// Arrange
		await using var factory = new AutonomicsWebApplicationFactory();
		using var client = CreateClient(factory);
		var body = ValidSettings();
		body["throttle"]!["baselineExcludedTags"] = JsonNode.Parse(tagsJson);

		// Act
		using var response = await SendPutAsync(client, SettingsPath, body);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
		response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
		if (message is not null)
		{
			(await ReadAsync(response))["errors"]!["throttle.baselineExcludedTags"]![0]!.GetValue<string>().ShouldBe(message);
		}

		using var get = await client.GetAsync(new Uri(SettingsPath, UriKind.Relative), TestContext.Current.CancellationToken);
		(await ReadAsync(get))["updatedAt"].ShouldBeNull();
	}

	[Fact]
	public async Task GetHrZonesOnAnEmptyDatabaseShouldBeAnEmptyListAsync()
	{
		// Arrange
		await using var factory = new AutonomicsWebApplicationFactory();
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri(HrZonesPath, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var list = await response.Content.ReadFromJsonAsync<JsonArray>(TestContext.Current.CancellationToken);
		list.ShouldNotBeNull();
		list.ShouldBeEmpty();
	}

	[Theory]
	[InlineData("percentMax", 95, 114, 133, 152, 171)]
	[InlineData("hrr", 120, 134, 148, 162, 176)]
	public async Task PostHrZonesShouldDeriveTheFloorsFromTheMethodAsync(string method, int z1, int z2, int z3, int z4, int z5)
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var body = Profile("2017-01-01", method, 190, 50);

		// Act
		using var response = await SendPostAsync(client, HrZonesPath, body);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.Created);
		var json = await ReadAsync(response);
		json["id"]!.GetValue<long>().ShouldBeGreaterThan(0);
		json["validFrom"]!.GetValue<string>().ShouldBe("2017-01-01");
		json["method"]!.GetValue<string>().ShouldBe(method);
		json["maxHrBpm"]!.GetValue<int>().ShouldBe(190);
		json["restingHrBpm"]!.GetValue<int>().ShouldBe(50);
		FloorKeys.Select(k => json[k]!.GetValue<int>()).ShouldBe([z1, z2, z3, z4, z5]);
	}

	[Fact]
	public async Task PostHrZonesWithGivenFloorsShouldKeepThemAsGivenAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var body = Profile("2017-01-01", "garmin", 190, 50);
		SetFloors(body, 100, 120, 140, 160, 180);
		body["note"] = "from the watch";

		// Act
		using var response = await SendPostAsync(client, HrZonesPath, body);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.Created);
		var json = await ReadAsync(response);
		json["method"]!.GetValue<string>().ShouldBe("garmin");
		json["z1Floor"]!.GetValue<int>().ShouldBe(100);
		json["z5Floor"]!.GetValue<int>().ShouldBe(180);
		json["note"]!.GetValue<string>().ShouldBe("from the watch");
	}

	[Theory]
	[InlineData("garminWithoutFloors")]
	[InlineData("floorsNotAscending")]
	[InlineData("floorsEqual")]
	[InlineData("floorsPartial")]
	[InlineData("floorAboveMax")]
	[InlineData("restingNotBelowMax")]
	[InlineData("floorZero")]
	[InlineData("unknownMethod")]
	[InlineData("numericMethod")]
	[InlineData("numericMethodWithFloors")]
	[InlineData("numericMethodInRange")]
	[InlineData("missingMaxHr")]
	public async Task PostHrZonesShouldRejectInvalidProfilesAsync(string defect)
	{
		// Arrange
		await using var factory = new AutonomicsWebApplicationFactory();
		using var client = CreateClient(factory);
		var body = DefectiveProfile(defect);

		// Act
		using var response = await SendPostAsync(client, HrZonesPath, body);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
		response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
		using var get = await client.GetAsync(new Uri(HrZonesPath, UriKind.Relative), TestContext.Current.CancellationToken);
		(await get.Content.ReadFromJsonAsync<JsonArray>(TestContext.Current.CancellationToken))!.ShouldBeEmpty();
	}

	[Fact]
	public async Task PostHrZonesOnAnExistingValidFromShouldConflictAndNameTheReplaceRouteAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		using var first = await SendPostAsync(client, HrZonesPath, Profile("2017-01-01", "percentMax", 190, 50));

		// Act
		using var response = await SendPostAsync(client, HrZonesPath, Profile("2017-01-01", "percentMax", 188, 50));

		// Assert
		first.StatusCode.ShouldBe(HttpStatusCode.Created);
		response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
		response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
		(await ReadAsync(response))["title"]!.GetValue<string>().ShouldContain("PUT");
		using var get = await client.GetAsync(new Uri(HrZonesPath, UriKind.Relative), TestContext.Current.CancellationToken);
		(await get.Content.ReadFromJsonAsync<JsonArray>(TestContext.Current.CancellationToken))!.Count.ShouldBe(1);
	}

	[Theory]
	[InlineData("2016-12-31")]
	[InlineData("2018-06-01")]
	[InlineData("2019-01-01")]
	public async Task PostHrZonesBeforeBetweenOrAfterShouldBeCreatedAsync(string validFrom)
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		using var first = await SendPostAsync(client, HrZonesPath, Profile("2017-01-01", "percentMax", 190, 50));
		using var second = await SendPostAsync(client, HrZonesPath, Profile("2020-06-01", "hrr", 188, 52));

		// Act
		using var response = await SendPostAsync(client, HrZonesPath, Profile(validFrom, "percentMax", 188, 50));

		// Assert
		first.StatusCode.ShouldBe(HttpStatusCode.Created);
		second.StatusCode.ShouldBe(HttpStatusCode.Created);
		response.StatusCode.ShouldBe(HttpStatusCode.Created);
		using var get = await client.GetAsync(new Uri(HrZonesPath, UriKind.Relative), TestContext.Current.CancellationToken);
		var list = await get.Content.ReadFromJsonAsync<JsonArray>(TestContext.Current.CancellationToken);
		list!.Select(p => p!["validFrom"]!.GetValue<string>()).ShouldBe(new[] { "2017-01-01", "2020-06-01", validFrom }.OrderByDescending(d => d, StringComparer.Ordinal));
	}

	[Fact]
	public async Task PostHrZonesBeforeTheOldestShouldBeCreatedAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		using var first = await SendPostAsync(client, HrZonesPath, Profile("2017-01-01", "percentMax", 190, 50));

		// Act
		using var response = await SendPostAsync(client, HrZonesPath, Profile("2016-12-31", "percentMax", 188, 50));

		// Assert
		first.StatusCode.ShouldBe(HttpStatusCode.Created);
		response.StatusCode.ShouldBe(HttpStatusCode.Created);
		var json = await ReadAsync(response);
		json["validFrom"]!.GetValue<string>().ShouldBe("2016-12-31");
		json["id"]!.GetValue<long>().ShouldBeGreaterThan(0);
		using var get = await client.GetAsync(new Uri(HrZonesPath, UriKind.Relative), TestContext.Current.CancellationToken);
		var list = await get.Content.ReadFromJsonAsync<JsonArray>(TestContext.Current.CancellationToken);
		list!.Select(p => p!["validFrom"]!.GetValue<string>()).ShouldBe(["2017-01-01", "2016-12-31"]);
	}

	[Fact]
	public async Task PostHrZonesRacingForTheSameFreeValidFromShouldConflictNotFailAsync()
	{
		// Arrange: the interceptor inserts the same date on its own connection after the store's check, just before its save.
		var connection = await postgres.CreateDatabaseAsync();
		await using var source = NpgsqlDataSource.Create(connection);
		var options = new DbContextOptionsBuilder<AutonomicsDbContext>().UseNpgsql(source).AddInterceptors(new InsertBeforeSaveInterceptor(source)).Options;
		var store = new SettingsStore(new FixedContextFactory(options), TimeProvider.System);
		var profile = new HrZoneProfileDto { Id = 0, ValidFrom = new DateOnly(2017, 1, 1), Method = HrZoneMethod.PercentMax, MaxHrBpm = 190, RestingHrBpm = 50, Z1Floor = 95, Z2Floor = 114, Z3Floor = 133, Z4Floor = 152, Z5Floor = 171 };

		// Act
		var stored = await store.AppendHrZoneProfileAsync(profile, TestContext.Current.CancellationToken);

		// Assert
		stored.ShouldBeNull();
		(await store.GetHrZoneProfilesAsync(TestContext.Current.CancellationToken)).Count.ShouldBe(1);
	}

	[Fact]
	public async Task PutHrZonesShouldReplaceTheProfileKeepingItsIdAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		using var older = await SendPostAsync(client, HrZonesPath, Profile("2016-01-01", "percentMax", 185, 55));
		using var created = await SendPostAsync(client, HrZonesPath, Profile("2017-01-01", "percentMax", 190, 50));
		var id = (await ReadAsync(created))["id"]!.GetValue<long>();
		var replacement = Profile("2017-01-01", "hrr", 180, 48);
		replacement["note"] = "corrected";

		// Act
		using var response = await SendPutAsync(client, HrZonesPath + "/2017-01-01", replacement);

		// Assert
		older.StatusCode.ShouldBe(HttpStatusCode.Created);
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = await ReadAsync(response);
		json["id"]!.GetValue<long>().ShouldBe(id);
		json["validFrom"]!.GetValue<string>().ShouldBe("2017-01-01");
		json["method"]!.GetValue<string>().ShouldBe("hrr");
		json["maxHrBpm"]!.GetValue<int>().ShouldBe(180);
		json["note"]!.GetValue<string>().ShouldBe("corrected");
		FloorKeys.Select(k => json[k]!.GetValue<int>()).ShouldBe([114, 127, 140, 154, 167]);
		using var get = await client.GetAsync(new Uri(HrZonesPath, UriKind.Relative), TestContext.Current.CancellationToken);
		var list = await get.Content.ReadFromJsonAsync<JsonArray>(TestContext.Current.CancellationToken);
		list!.Count.ShouldBe(2);
		list[0]!["id"]!.GetValue<long>().ShouldBe(id);
		list[0]!["maxHrBpm"]!.GetValue<int>().ShouldBe(180);
		list[1]!["maxHrBpm"]!.GetValue<int>().ShouldBe(185);
	}

	[Fact]
	public async Task PutHrZonesForAnUnknownDateShouldBeNotFoundAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		using var first = await SendPostAsync(client, HrZonesPath, Profile("2017-01-01", "percentMax", 190, 50));

		// Act
		using var response = await SendPutAsync(client, HrZonesPath + "/2018-01-01", Profile("2018-01-01", "percentMax", 188, 50));

		// Assert
		first.StatusCode.ShouldBe(HttpStatusCode.Created);
		response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
		response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
		(await ReadAsync(response))["title"]!.GetValue<string>().ShouldContain("2018-01-01");
	}

	[Fact]
	public async Task PutHrZonesWithADifferentBodyDateShouldBeABadRequestAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		using var first = await SendPostAsync(client, HrZonesPath, Profile("2017-01-01", "percentMax", 190, 50));

		// Act
		using var response = await SendPutAsync(client, HrZonesPath + "/2017-01-01", Profile("2017-01-02", "percentMax", 188, 50));

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
		response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
		using var get = await client.GetAsync(new Uri(HrZonesPath, UriKind.Relative), TestContext.Current.CancellationToken);
		var list = await get.Content.ReadFromJsonAsync<JsonArray>(TestContext.Current.CancellationToken);
		list!.Single()!["maxHrBpm"]!.GetValue<int>().ShouldBe(190);
	}

	[Theory]
	[InlineData("not-a-date")]
	[InlineData("2017-13-01")]
	[InlineData("20170101")]
	public async Task PutHrZonesWithAMalformedRouteDateShouldBeAValidationProblemAsync(string route)
	{
		// Arrange
		await using var factory = new AutonomicsWebApplicationFactory();
		using var client = CreateClient(factory);

		// Act
		using var response = await SendPutAsync(client, HrZonesPath + "/" + route, Profile("2017-01-01", "percentMax", 190, 50));

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
		response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
		(await ReadAsync(response))["errors"]!.AsObject().ContainsKey("validFrom").ShouldBeTrue();
	}

	[Theory]
	[InlineData("garminWithoutFloors")]
	[InlineData("floorsNotAscending")]
	[InlineData("unknownMethod")]
	[InlineData("numericMethodInRange")]
	public async Task PutHrZonesShouldRejectInvalidProfilesAsync(string defect)
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		using var first = await SendPostAsync(client, HrZonesPath, Profile("2017-01-01", "percentMax", 190, 50));

		// Act
		using var response = await SendPutAsync(client, HrZonesPath + "/2017-01-01", DefectiveProfile(defect));

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
		response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
	}

	[Fact]
	public async Task PutHrZonesWithoutADatabaseShouldBeUnavailableAsync()
	{
		// Arrange
		await using var factory = AutonomicsWebApplicationFactory.WithoutDatabase();
		using var client = CreateClient(factory);

		// Act
		using var response = await SendPutAsync(client, HrZonesPath + "/2017-01-01", Profile("2017-01-01", "percentMax", 190, 50));

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
	}

	[Fact]
	public async Task DeleteHrZonesShouldRemoveTheProfileAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		using var created = await SendPostAsync(client, HrZonesPath, Profile("2017-01-01", "percentMax", 190, 50));

		// Act
		using var response = await client.DeleteAsync(new Uri(HrZonesPath + "/2017-01-01", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		created.StatusCode.ShouldBe(HttpStatusCode.Created);
		response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
		response.Content.Headers.ContentType.ShouldBeNull();
		(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBe(string.Empty);
		using var get = await client.GetAsync(new Uri(HrZonesPath, UriKind.Relative), TestContext.Current.CancellationToken);
		(await get.Content.ReadFromJsonAsync<JsonArray>(TestContext.Current.CancellationToken))!.ShouldBeEmpty();
	}

	[Fact]
	public async Task DeleteHrZonesForAnUnknownDateShouldBeNotFoundAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		using var first = await SendPostAsync(client, HrZonesPath, Profile("2017-01-01", "percentMax", 190, 50));

		// Act
		using var response = await client.DeleteAsync(new Uri(HrZonesPath + "/2018-01-01", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		first.StatusCode.ShouldBe(HttpStatusCode.Created);
		response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
		response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
		(await ReadAsync(response))["title"]!.GetValue<string>().ShouldContain("2018-01-01");
		using var get = await client.GetAsync(new Uri(HrZonesPath, UriKind.Relative), TestContext.Current.CancellationToken);
		var list = await get.Content.ReadFromJsonAsync<JsonArray>(TestContext.Current.CancellationToken);
		list!.Single()!["validFrom"]!.GetValue<string>().ShouldBe("2017-01-01");
	}

	[Fact]
	public async Task DeleteHrZonesWithBadDateShouldBeBadRequestAsync()
	{
		// Arrange
		await using var factory = new AutonomicsWebApplicationFactory();
		using var client = CreateClient(factory);

		// Act
		using var response = await client.DeleteAsync(new Uri(HrZonesPath + "/not-a-date", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
		response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
		(await ReadAsync(response))["errors"]!.AsObject().ContainsKey("validFrom").ShouldBeTrue();
	}

	[Fact]
	public async Task DeleteHrZonesWithoutDatabaseShouldBeUnavailableAsync()
	{
		// Arrange
		await using var factory = AutonomicsWebApplicationFactory.WithoutDatabase();
		using var client = CreateClient(factory);

		// Act
		using var response = await client.DeleteAsync(new Uri(HrZonesPath + "/2017-01-01", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
	}

	[Fact]
	public async Task PostHrZonesShouldAcceptTheTopFloorEqualToTheMaximumAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var body = Profile("2017-01-01", "garmin", 190, 50);
		SetFloors(body, 100, 120, 140, 160, 190);

		// Act
		using var response = await SendPostAsync(client, HrZonesPath, body);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.Created);
		(await ReadAsync(response))["z5Floor"]!.GetValue<int>().ShouldBe(190);
	}

	[Fact]
	public async Task GetHrZonesShouldListTheNewestProfileFirstAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		using var first = await SendPostAsync(client, HrZonesPath, Profile("2017-01-01", "percentMax", 190, 50));
		using var second = await SendPostAsync(client, HrZonesPath, Profile("2020-06-01", "hrr", 188, 52));

		// Act
		using var response = await client.GetAsync(new Uri(HrZonesPath, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		first.StatusCode.ShouldBe(HttpStatusCode.Created);
		second.StatusCode.ShouldBe(HttpStatusCode.Created);
		var list = await response.Content.ReadFromJsonAsync<JsonArray>(TestContext.Current.CancellationToken);
		list.ShouldNotBeNull();
		list.Select(p => p!["validFrom"]!.GetValue<string>()).ShouldBe(["2020-06-01", "2017-01-01"]);
	}

	[Fact]
	public async Task PutSettingsShouldReprojectActivitiesWhenTheRulesChangeAsync()
	{
		// Arrange
		var main = await postgres.CreateDatabaseAsync();
		var blobs = await postgres.CreateBlobDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(main, _time, blobs);
		using var client = CreateClient(factory);
		await SeedActivityAsync(main, factory, RunId);
		using var projected = await PostActivitiesReprocessAsync(client);
		projected.StatusCode.ShouldBe(HttpStatusCode.OK);
		const string workoutSql = "SELECT workout_type FROM activities WHERE activity_id = 90000000010";
		(await ScalarAsync(main, workoutSql)).ShouldBe("other");
		var settings = await ReadAsync(await client.GetAsync(new Uri(SettingsPath, UriKind.Relative), TestContext.Current.CancellationToken));
		settings["runClassification"] = JsonNode.Parse("""{"rules":[{"name":"All trails","workoutType":"trail"}]}""");

		// Act
		using var put = await SendPutAsync(client, SettingsPath, settings);

		// Assert
		put.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await ScalarAsync(main, workoutSql)).ShouldBe("trail");
	}

	// passes-at-base: unchanged rules must not reprocess; the red test is the one above
	[Fact]
	public async Task PutSettingsShouldNotReprojectWhenTheRulesAreUnchangedAsync()
	{
		// Arrange
		var main = await postgres.CreateDatabaseAsync();
		var blobs = await postgres.CreateBlobDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(main, _time, blobs);
		using var client = CreateClient(factory);
		await SeedActivityAsync(main, factory, RunId);
		using var projected = await PostActivitiesReprocessAsync(client);
		projected.StatusCode.ShouldBe(HttpStatusCode.OK);
		var before = await ScalarAsync(main, ProjectedAtSql);
		var settings = await ReadAsync(await client.GetAsync(new Uri(SettingsPath, UriKind.Relative), TestContext.Current.CancellationToken));
		settings["throttle"] = new JsonObject { ["minimumSignals"] = 3 };
		_time.Advance(TimeSpan.FromHours(2));

		// Act
		using var put = await SendPutAsync(client, SettingsPath, settings);

		// Assert
		put.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await ScalarAsync(main, ProjectedAtSql)).ShouldBe(before);
	}

	// passes-at-base: Z2 limits are read-time only; this locks that a Z2-only save never reprojects activities
	[Fact]
	public async Task PutSettingsShouldNotReprojectWhenOnlyTheZ2LimitsChangeAsync()
	{
		// Arrange
		var main = await postgres.CreateDatabaseAsync();
		var blobs = await postgres.CreateBlobDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(main, _time, blobs);
		using var client = CreateClient(factory);
		await SeedActivityAsync(main, factory, RunId);
		using var projected = await PostActivitiesReprocessAsync(client);
		projected.StatusCode.ShouldBe(HttpStatusCode.OK);
		var before = await ScalarAsync(main, ProjectedAtSql);
		var settings = await ReadAsync(await client.GetAsync(new Uri(SettingsPath, UriKind.Relative), TestContext.Current.CancellationToken));
		((JsonObject)settings["runClassification"]!)["z2MaxAvgHrBpm"] = 120;
		((JsonObject)settings["runClassification"]!)["z2MaxZ4Min"] = 3.5;
		_time.Advance(TimeSpan.FromHours(2));

		// Act
		using var put = await SendPutAsync(client, SettingsPath, settings);

		// Assert
		put.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await ScalarAsync(main, ProjectedAtSql)).ShouldBe(before);
	}

	[Fact]
	public async Task PutSettingsShouldReprojectActivitiesWhenTheCadenceLockThresholdsChangeAsync()
	{
		// Arrange
		var main = await postgres.CreateDatabaseAsync();
		var blobs = await postgres.CreateBlobDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(main, _time, blobs);
		using var client = CreateClient(factory);
		await SeedActivityAsync(main, factory, RunId);
		using var projected = await PostActivitiesReprocessAsync(client);
		projected.StatusCode.ShouldBe(HttpStatusCode.OK);
		var before = await ScalarAsync(main, ProjectedAtSql);
		var settings = await ReadAsync(await client.GetAsync(new Uri(SettingsPath, UriKind.Relative), TestContext.Current.CancellationToken));

		// Only the threshold changes: the stored rules stay, so the reprocess can only have come from the threshold.
		((JsonObject)settings["runClassification"]!)["cadenceLockHrBpm"] = 150;
		_time.Advance(TimeSpan.FromHours(2));

		// Act
		using var put = await SendPutAsync(client, SettingsPath, settings);

		// Assert
		put.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await ScalarAsync(main, ProjectedAtSql)).ShouldNotBe(before);
	}

	[Fact]
	public async Task PostHrZonesShouldReprojectActivitiesFromTheWrittenDateAsync()
	{
		// Arrange
		var main = await postgres.CreateDatabaseAsync();
		var blobs = await postgres.CreateBlobDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(main, _time, blobs);
		using var client = CreateClient(factory);
		using var first = await SendPostAsync(client, HrZonesPath, Profile("2000-01-01", "percentMax", 190, 50));
		first.StatusCode.ShouldBe(HttpStatusCode.Created);
		await SeedActivityAsync(main, factory, RunId);
		using var projected = await PostActivitiesReprocessAsync(client);
		projected.StatusCode.ShouldBe(HttpStatusCode.OK);
		var before = await ScalarAsync(main, ZonesSql);

		// Act: 2026-02-01 lies between 2000-01-01 and the seed activity's date (2026-11-22).
		using var response = await SendPostAsync(client, HrZonesPath, Profile("2026-02-01", "percentMax", 150, 50));

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.Created);
		(await ScalarAsync(main, ZonesSql)).ShouldNotBe(before);
	}

	[Fact]
	public async Task PutHrZonesShouldReprojectActivitiesWithTheNewFloorsAsync()
	{
		// Arrange
		var main = await postgres.CreateDatabaseAsync();
		var blobs = await postgres.CreateBlobDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(main, _time, blobs);
		using var client = CreateClient(factory);
		await TestSql.ExecuteAsync(main, "INSERT INTO hr_zone_profiles (valid_from, max_hr_bpm, resting_hr_bpm, z1_floor, z2_floor, z3_floor, z4_floor, z5_floor, method) VALUES ('2000-01-01', 190, 50, 95, 114, 133, 152, 171, 'percent_max')");
		await SeedActivityAsync(main, factory, RunId);
		using var projected = await PostActivitiesReprocessAsync(client);
		projected.StatusCode.ShouldBe(HttpStatusCode.OK);
		var before = await ScalarAsync(main, ZonesSql);

		// Act
		using var put = await SendPutAsync(client, HrZonesPath + "/2000-01-01", Profile("2000-01-01", "percentMax", 150, 50));

		// Assert
		put.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await ScalarAsync(main, ZonesSql)).ShouldNotBe(before);
	}

	[Fact]
	public async Task PutHrZonesShouldReprojectOnlyTheDatesTheEditedProfileCoversAsync()
	{
		// Arrange
		var main = await postgres.CreateDatabaseAsync();
		var blobs = await postgres.CreateBlobDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(main, _time, blobs);
		using var client = CreateClient(factory);
		await TestSql.ExecuteAsync(main, "INSERT INTO hr_zone_profiles (valid_from, max_hr_bpm, resting_hr_bpm, z1_floor, z2_floor, z3_floor, z4_floor, z5_floor, method) VALUES ('2000-01-01', 190, 50, 95, 114, 133, 152, 171, 'percent_max')");
		await TestSql.ExecuteAsync(main, "INSERT INTO hr_zone_profiles (valid_from, max_hr_bpm, resting_hr_bpm, z1_floor, z2_floor, z3_floor, z4_floor, z5_floor, method) VALUES ('2026-06-01', 180, 48, 90, 108, 126, 144, 162, 'percent_max')");
		await SeedActivityAsync(main, factory, RunId);
		await SeedActivityAsync(main, factory, SecondRunId);
		await TestSql.ExecuteAsync(main, "UPDATE garmin_activity_raw SET start_time_local = '2026-03-01 08:00:00' WHERE activity_id = 90000000010");
		using var projected = await PostActivitiesReprocessAsync(client);
		projected.StatusCode.ShouldBe(HttpStatusCode.OK);
		static string ProjectedAtOf(long id) => $"SELECT to_char(projected_at AT TIME ZONE 'UTC', 'YYYY-MM-DD\"T\"HH24:MI:SS.US\"0Z\"') FROM activities WHERE activity_id = {id}";
		static string ZonesOf(long id) => $"SELECT concat_ws(',', z1_s, z2_s, z3_s, z4_s, z5_s) FROM activities WHERE activity_id = {id}";
		var olderProjectedAt = await ScalarAsync(main, ProjectedAtOf(RunId));
		var olderZones = await ScalarAsync(main, ZonesOf(RunId));
		var newerProjectedAt = await ScalarAsync(main, ProjectedAtOf(SecondRunId));
		_time.Advance(TimeSpan.FromHours(2));

		// Act: the edited profile covers 2000-01-01 up to the day before 2026-06-01; the newer activity stays untouched.
		using var put = await SendPutAsync(client, HrZonesPath + "/2000-01-01", Profile("2000-01-01", "percentMax", 170, 46));

		// Assert
		put.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await ScalarAsync(main, ProjectedAtOf(RunId))).ShouldNotBe(olderProjectedAt);
		(await ScalarAsync(main, ZonesOf(RunId))).ShouldNotBe(olderZones);
		(await ScalarAsync(main, ProjectedAtOf(SecondRunId))).ShouldBe(newerProjectedAt);
	}

	[Fact]
	public async Task PutSettingsShouldKeepTheSettingsAndAnswer500WhenTheReprocessFailsAsync()
	{
		// Arrange
		var main = await postgres.CreateDatabaseAsync();
		var blobs = await postgres.CreateBlobDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(main, _time, blobs);
		using var client = CreateClient(factory);
		await SeedActivityAsync(main, factory, RunId);
		var garbage = Encoding.UTF8.GetBytes("not a zip");
		var garbageSha = Convert.ToHexStringLower(SHA256.HashData(garbage));
		await TestSql.ExecuteAsync(blobs, $"UPDATE activity_fit_blobs SET zip_bytes = '\\x{Convert.ToHexStringLower(garbage)}', sha256 = '{garbageSha}' WHERE activity_id = {RunId}");
		await TestSql.ExecuteAsync(main, $"UPDATE garmin_activity_raw SET fit_sha256 = '{garbageSha}' WHERE activity_id = {RunId}");
		var settings = await ReadAsync(await client.GetAsync(new Uri(SettingsPath, UriKind.Relative), TestContext.Current.CancellationToken));
		settings["runClassification"] = JsonNode.Parse("""{"rules":[{"name":"All trails","workoutType":"trail"}]}""");

		// Act
		using var put = await SendPutAsync(client, SettingsPath, settings);
		using var get = await client.GetAsync(new Uri(SettingsPath, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		put.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
		put.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
		var problem = await ReadAsync(put);
		problem["type"]!.GetValue<string>().ShouldBe("urn:autonomics:problem:reprocess-integrity");
		problem["title"]!.GetValue<string>().ShouldBe("Settings saved; the reprocess failed.");
		problem["detail"]!.GetValue<string>().ShouldContain(RunId.ToString(CultureInfo.InvariantCulture));
		var stored = await ReadAsync(get);
		stored["runClassification"]!["rules"]!.AsArray().Single()!["name"]!.GetValue<string>().ShouldBe("All trails");
	}

	// hrvIntervalsFloorMs is nullable (null by default) and asserted on its own, so it never reaches GetValue<double>.
	[Fact]
	public async Task PutSettingsShouldRoundTripTheStrengthSectionAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var body = ValidSettings();
		body["strength"] = new JsonObject
		{
			["exercises"] = new JsonArray(new JsonObject { ["exercise"] = "Squat", ["minReps"] = 8, ["maxReps"] = 12, ["incrementKg"] = 2.5 }),
		};

		// Act
		using var put = await SendPutAsync(client, SettingsPath, body);
		using var get = await client.GetAsync(new Uri(SettingsPath, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		put.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = await ReadAsync(get);
		var exercise = json["strength"]!["exercises"]!.AsArray().Single()!;
		(exercise["exercise"]!.GetValue<string>(), exercise["minReps"]!.GetValue<int>(), exercise["maxReps"]!.GetValue<int>(), exercise["incrementKg"]!.GetValue<double>()).ShouldBe(("Squat", 8, 12, 2.5));
	}

	[Theory]
	[InlineData("""[{"exercise":"Squat","minReps":0,"maxReps":12}]""", "strength.exercises[0].minReps")]
	[InlineData("""[{"exercise":"  ","minReps":8,"maxReps":12}]""", "strength.exercises[0].exercise")]
	[InlineData("""[{"exercise":"Squat","minReps":12,"maxReps":8}]""", "strength.exercises[0].minReps")]
	[InlineData("""[{"exercise":"Squat","minReps":8,"maxReps":12,"incrementKg":0}]""", "strength.exercises[0].incrementKg")]
	[InlineData("""[{"exercise":"Leg Press","minReps":8,"maxReps":12},{"exercise":"leg press","minReps":5,"maxReps":9}]""", "strength.exercises[1].exercise")]
	public async Task PutSettingsShouldRefuseInvalidStrengthExercisesAsync(string exercisesJson, string field)
	{
		// Arrange
		await using var factory = new AutonomicsWebApplicationFactory();
		using var client = CreateClient(factory);
		var body = ValidSettings();
		body["strength"] = new JsonObject { ["exercises"] = JsonNode.Parse(exercisesJson) };

		// Act
		using var put = await SendPutAsync(client, SettingsPath, body);

		// Assert
		put.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
		var problem = await ReadAsync(put);
		problem["errors"]!.AsObject().ContainsKey(field).ShouldBeTrue();
	}

	private static IEnumerable<(string Key, double Value)> NumericThrottle(JsonObject throttle) => throttle.Where(p => p.Key is not ("baselineExcludedTags" or "hrvIntervalsFloorMs")).Select(p => (p.Key, p.Value!.GetValue<double>()));

	private static JsonArray RouteRules() =>
	[
		new JsonObject { ["name"] = "River bend", ["namePattern"] = @"(?i)\briver\b", ["minElevationGainM"] = 0, ["maxElevationGainM"] = 50 },
		new JsonObject { ["name"] = "Hills" },
	];

	private static JsonObject ValidSettings() => new()
	{
		["throttle"] = new JsonObject { ["minimumSignals"] = 3 },
		["runClassification"] = new JsonObject { ["rules"] = new JsonArray(Rule("Long run")) },
		["targets"] = new JsonObject { ["weightMinKg"] = 70, ["weightMaxKg"] = 80, ["leanMassFloorKg"] = 55 },
	};

	private static JsonObject Rule(string name) => new()
	{
		["name"] = name,
		["workoutType"] = "longZ2",
		["typeKeys"] = new JsonArray("running"),
		["minDistanceM"] = 15000,
		["zone"] = 2,
		["minZoneS"] = 1800,
		["namePattern"] = "^long",
	};

	private static JsonObject Defective(string defect)
	{
		ArgumentNullException.ThrowIfNull(defect);
		var body = ValidSettings();
		if (defect.StartsWith("throttle:", StringComparison.Ordinal))
		{
			foreach (var assignment in defect["throttle:".Length..].Split(','))
			{
				var (key, value) = assignment.Split('=') is [var k, var v] ? (k, double.Parse(v, CultureInfo.InvariantCulture)) : throw new ArgumentException("Bad defect.", nameof(defect));
				body["throttle"]![key] = value;
			}

			return body;
		}

		var rules = body["runClassification"]!["rules"]!.AsArray();
		var rule = rules[0]!.AsObject();
		switch (defect)
		{
			case "minimumSignals0":
				body["throttle"]!["minimumSignals"] = 0;
				break;
			case "minimumSignals4":
				body["throttle"]!["minimumSignals"] = 4;
				break;
			case "weightMinAboveMax":
				body["targets"]!["weightMinKg"] = 90;
				break;
			case "badPattern":
				rule["namePattern"] = "(unclosed";
				break;
			case "zoneWithoutSeconds":
				rule.Remove("minZoneS");
				break;
			case "zoneOutOfRange":
				rule["zone"] = 6;
				break;
			case "duplicateName":
				rules.Add(Rule("Long run"));
				break;
			case "distanceRange":
				rule["maxDistanceM"] = 1000;
				break;
			case "durationRange":
				rule["minDurationS"] = 600;
				rule["maxDurationS"] = 300;
				break;
			case "workoutTypeNumber":
				rule["workoutType"] = 99;
				break;
			case "workoutTypeInRange":
				rule["workoutType"] = 0;
				break;
			case "nullRule":
				rules.Add(null);
				break;
			case "elevationRange":
				rule["minElevationGainMPerKm"] = 30;
				rule["maxElevationGainMPerKm"] = 10;
				break;
			default:
				throw new ArgumentOutOfRangeException(nameof(defect), defect, "Unknown defect.");
		}

		return body;
	}

	private static JsonObject Profile(string validFrom, string method, int max, int resting) => new()
	{
		["validFrom"] = validFrom,
		["method"] = method,
		["maxHrBpm"] = max,
		["restingHrBpm"] = resting,
	};

	private static void SetFloors(JsonObject body, int z1, int z2, int z3, int z4, int z5)
	{
		body["z1Floor"] = z1;
		body["z2Floor"] = z2;
		body["z3Floor"] = z3;
		body["z4Floor"] = z4;
		body["z5Floor"] = z5;
	}

	private static JsonObject DefectiveProfile(string defect)
	{
		var body = Profile("2017-01-01", "garmin", 190, 50);
		switch (defect)
		{
			case "garminWithoutFloors":
				break;
			case "floorsNotAscending":
				SetFloors(body, 100, 140, 120, 160, 180);
				break;
			case "floorsEqual":
				SetFloors(body, 100, 120, 120, 160, 180);
				break;
			case "floorsPartial":
				body["method"] = "percentMax";
				body["z1Floor"] = 100;
				body["z2Floor"] = 120;
				break;
			case "floorAboveMax":
				SetFloors(body, 100, 120, 140, 160, 200);
				break;
			case "floorZero":
				SetFloors(body, 0, 120, 140, 160, 180);
				break;
			case "restingNotBelowMax":
				body["method"] = "percentMax";
				body["restingHrBpm"] = 190;
				break;
			case "unknownMethod":
				body["method"] = "magic";
				break;
			case "numericMethod":
				body["method"] = 7;
				break;
			case "numericMethodWithFloors":
				body["method"] = 7;
				SetFloors(body, 100, 120, 140, 160, 180);
				break;
			case "numericMethodInRange":
				body["method"] = 0;
				break;
			case "missingMaxHr":
				body.Remove("maxHrBpm");
				break;
			default:
				throw new ArgumentOutOfRangeException(nameof(defect), defect, "Unknown defect.");
		}

		return body;
	}

	private static async Task<HttpResponseMessage> SendPutAsync(HttpClient client, string path, JsonNode body)
	{
		using var content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
		return await client.PutAsync(new Uri(path, UriKind.Relative), content, TestContext.Current.CancellationToken);
	}

	private static async Task<HttpResponseMessage> SendPostAsync(HttpClient client, string path, JsonNode body)
	{
		using var content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
		return await client.PostAsync(new Uri(path, UriKind.Relative), content, TestContext.Current.CancellationToken);
	}

	private static async Task<HttpResponseMessage> PostActivitiesReprocessAsync(HttpClient client)
	{
		using var content = new StringContent("""{"scope":"activities"}""", Encoding.UTF8, "application/json");
		return await client.PostAsync(new Uri("/autonomics/api/reprocess", UriKind.Relative), content, TestContext.Current.CancellationToken);
	}

	private static async Task<JsonObject> ReadAsync(HttpResponseMessage response)
	{
		var json = await response.Content.ReadFromJsonAsync<JsonObject>(TestContext.Current.CancellationToken);
		json.ShouldNotBeNull();
		return json;
	}

	private static HttpClient CreateClient(AutonomicsWebApplicationFactory factory) =>
		factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

	private static async Task<string> ScalarAsync(string connection, string sql) => (string)(await TestSql.ScalarAsync(connection, sql))!;

	private sealed class FixedContextFactory(DbContextOptions<AutonomicsDbContext> options) : IDbContextFactory<AutonomicsDbContext>
	{
		public AutonomicsDbContext CreateDbContext() => new(options);
	}

	private sealed class InsertBeforeSaveInterceptor(NpgsqlDataSource source) : SaveChangesInterceptor
	{
		public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
		{
			await using var command = source.CreateCommand("INSERT INTO hr_zone_profiles (valid_from, max_hr_bpm, resting_hr_bpm, z1_floor, z2_floor, z3_floor, z4_floor, z5_floor, method) VALUES ('2017-01-01', 190, 50, 95, 114, 133, 152, 171, 'percent_max')");
			await command.ExecuteNonQueryAsync(cancellationToken);
			return result;
		}
	}
}
