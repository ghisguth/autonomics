using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Autonomics.Models;
using Autonomics.ReadModels;
using Autonomics.Storage.Entities;
using Autonomics.Testing;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

/// <summary>The Markdown export route end to end: real Postgres (the shared fixture), invented rows, a fixed clock, a committed golden.</summary>
public sealed class ExportComponentTests(PostgresFixture postgres)
{
	private const string Path = "/autonomics/api/export/markdown";

	private static readonly DateOnly Monday = new(2026, 12, 7);

	private static readonly string[] Headings =
	[
		"## Readiness Throttle",
		"## Executive Summary",
		"## Weekly Summary",
		"## VO2 Max & Training Status",
		"## Training Load (Monthly Cumulative)",
		"## HRV & Recovery",
		"## Sleep — Daily Detail",
		"## Cardiovascular & Vital Signs",
		"## Energy, Activity & Hydration",
		"## Body Composition",
		"## Run Workout Comparison (like-for-like)",
		"## Strength Training — Progression by Routine",
		"## Activities",
	];

	[Fact]
	public async Task GetMarkdownShouldMatchTheCommittedGoldenAsync()
	{
		// Arrange
		await using var factory = await CreateFactoryAsync();
		using var client = CreateClient(factory);
		await SeedAsync(factory);
		var version = await VersionAsync(client);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?from=2026-12-07&to=2026-12-13", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var text = (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Replace(version, "<version>", StringComparison.Ordinal);
		BaselineFile.Verify(text, "Baselines/ExportMarkdown.md");
	}

	[Fact]
	public async Task ExportShouldGradePlannedZ2WithTheStoredCeilingsAsync()
	{
		// Arrange: eight long runs at 150 bpm; the default 130 ceiling flags all of them, a stored 200 lets them compare.
		await using var factory = await CreateFactoryAsync();
		using var client = CreateClient(factory);
		var runs = Enumerable.Range(0, 8).Select(i => LongZ2Run(Monday.AddDays(i), 17500m, 4.7m, 150)).ToArray();
		await RollupSeed.AddActivitiesAsync(factory, runs);
		var range = "?from=2026-12-07&to=2026-12-14";

		// Act
		var defaultText = await GetTextAsync(client, range);

		// Assert: every run is flagged and nothing compares.
		defaultText.ShouldContain("planned Z2, avg HR 150 bpm (limit 130)");
		defaultText.ShouldNotContain("Δ median (window");

		// Act: raise the stored heart-rate ceiling above the runs' average.
		var settings = (await GetJsonAsync(client, "/autonomics/api/settings"))!;
		((JsonObject)settings["runClassification"]!)["z2MaxAvgHrBpm"] = 200;
		using var body = new StringContent(settings.ToJsonString(), Encoding.UTF8, "application/json");
		using var put = await client.PutAsync(new Uri("/autonomics/api/settings", UriKind.Relative), body, TestContext.Current.CancellationToken);
		put.StatusCode.ShouldBe(HttpStatusCode.OK);
		var storedText = await GetTextAsync(client, range);

		// Assert
		storedText.ShouldNotContain("planned Z2");
		storedText.ShouldContain("Δ median (window 3)");
	}

	[Fact]
	public async Task ExportShouldNameTheRouteAndHideTheActivityNameOfARoutedLongRunAsync()
	{
		// Arrange: a route rule for the river loop and one long run whose raw name carries a place.
		await using var factory = await CreateFactoryAsync();
		using var client = CreateClient(factory);
		var settings = (await GetJsonAsync(client, "/autonomics/api/settings"))!;
		((JsonObject)settings["runClassification"]!)["routes"] = new JsonArray(new JsonObject { ["name"] = "River bend", ["namePattern"] = @"(?i)\briver\b" });
		using var body = new StringContent(settings.ToJsonString(), Encoding.UTF8, "application/json");
		using var put = await client.PutAsync(new Uri("/autonomics/api/settings", UriKind.Relative), body, TestContext.Current.CancellationToken);
		put.StatusCode.ShouldBe(HttpStatusCode.OK);
		var run = LongZ2Run(Monday, 17500m, 4.7m, 120);
		run.Name = "River bend morning";
		await RollupSeed.AddActivitiesAsync(factory, run);

		// Act
		var text = await GetTextAsync(client, "?from=2026-12-07&to=2026-12-13");

		// Assert
		text.ShouldContain("### longZ2 — River bend (1 sessions)");
		text.ShouldNotContain("River bend morning");
	}

	[Fact]
	public async Task GetMarkdownShouldAnswerAnAttachmentOfUtf8WithoutBomAndLineFeedsOnlyAsync()
	{
		// Arrange
		await using var factory = await CreateFactoryAsync();
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?from=2026-12-07&to=2026-12-13", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		response.Content.Headers.ContentType!.ToString().ShouldBe("text/markdown; charset=utf-8");
		var disposition = response.Content.Headers.ContentDisposition!;
		disposition.DispositionType.ShouldBe("attachment");
		disposition.FileName.ShouldBe("autonomics-2026-12-07-2026-12-13.md");
		var bytes = await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);
		bytes.Take(3).ShouldNotBe([0xEF, 0xBB, 0xBF]);
		var text = Encoding.UTF8.GetString(bytes);
		text.ShouldStartWith("# Health & Fitness Progress Report\n");
		text.ShouldNotContain("\r");
		text.ShouldEndWith("\n");
		text.ShouldNotEndWith("\n\n");
	}

	[Fact]
	public async Task GetMarkdownShouldPrintEveryHeadingInOrderForAFilledAndAnEmptyRangeAsync()
	{
		// Arrange
		await using var factory = await CreateFactoryAsync();
		using var client = CreateClient(factory);
		await SeedAsync(factory);

		// Act
		var filled = await GetTextAsync(client, "?from=2026-12-07&to=2026-12-13");
		var empty = await GetTextAsync(client, "?from=2025-01-01&to=2025-01-07");

		// Assert
		Headings.ShouldBe(HeadingsOf(filled));
		Headings.ShouldBe(HeadingsOf(empty));
		empty.ShouldContain("_No data in range._");
	}

	[Theory]
	[InlineData("", "from")]
	[InlineData("?from=2026-12-07", "to")]
	[InlineData("?from=07.12.2026&to=2026-12-09", "from")]
	[InlineData("?from=2026-12-09&to=2026-12-07", "to")]
	[InlineData("?from=2016-12-10&to=2026-12-18", "to")]
	[InlineData("?from=1899-12-01&to=1899-12-31", "from")]
	public async Task GetMarkdownShouldRefuseAMissingBadReversedTooLongOrUnsupportedRangeAsync(string query, string field)
	{
		// Arrange
		await using var factory = await CreateFactoryAsync();
		using var client = CreateClient(factory);

		foreach (var path in new[] { Path, "/api/export/markdown" })
		{
			// Act
			using var response = await client.GetAsync(new Uri(path + query, UriKind.Relative), TestContext.Current.CancellationToken);

			// Assert
			response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, path);
			response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
			var json = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
			json["errors"]!.AsObject().ContainsKey(field).ShouldBeTrue(path);
		}
	}

	[Fact]
	public async Task GetMarkdownWithoutADatabaseShouldAnswer503Async()
	{
		// Arrange
		await using var factory = AutonomicsWebApplicationFactory.WithoutDatabase();
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?from=2026-12-07&to=2026-12-13", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
	}

	[Fact]
	public async Task ExportServiceShouldReturnWhatTheReadRoutesReturnAsync()
	{
		// Arrange
		await using var factory = await CreateFactoryAsync();
		using var client = CreateClient(factory);
		await SeedAsync(factory);
		const string query = "?from=2026-12-07&to=2026-12-13";
		var options = factory.Services.GetRequiredService<IOptions<JsonOptions>>().Value.JsonSerializerOptions;

		// Act
		var data = await factory.Services.GetRequiredService<ExportService>().GetAsync(new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 13), TestContext.Current.CancellationToken);

		// Assert
		JsonNode.DeepEquals(Serialize(data.Summary, options), await GetJsonAsync(client, "/autonomics/api/summary" + query)).ShouldBeTrue("summary");
		JsonNode.DeepEquals(Serialize(data.Weekly, options), await GetJsonAsync(client, "/autonomics/api/weekly" + query)).ShouldBeTrue("weekly");
		JsonNode.DeepEquals(Serialize(data.Runs, options), await GetJsonAsync(client, "/autonomics/api/runs/comparisons" + query)).ShouldBeTrue("runs");
		JsonNode.DeepEquals(Serialize(data.Strength, options), await GetJsonAsync(client, "/autonomics/api/strength" + query)).ShouldBeTrue("strength");
		JsonNode.DeepEquals(Serialize(data.Activities, options), await GetJsonAsync(client, "/autonomics/api/activities" + query)).ShouldBeTrue("activities");
		JsonNode.DeepEquals(Serialize(data.Days, options), (await GetJsonAsync(client, "/autonomics/api/wellness" + query))!["days"]).ShouldBeTrue("wellness");
		JsonNode.DeepEquals(Serialize(data.Body, options), await GetJsonAsync(client, "/autonomics/api/body" + query)).ShouldBeTrue("body");
		JsonNode.DeepEquals(Serialize(data.ThrottleDays, options), await GetJsonAsync(client, "/autonomics/api/throttle/history" + query)).ShouldBeTrue("throttle history");
		JsonNode.DeepEquals(Serialize(data.Today, options), await GetJsonAsync(client, "/autonomics/api/throttle?date=2026-12-10")).ShouldBeTrue("throttle today");
		data.GeneratedAt.ShouldBe(new DateTimeOffset(2026, 12, 10, 22, 3, 0, TimeSpan.Zero));
	}

	[Fact]
	public async Task ExportWeeklyShouldMatchTheRouteWhenLongZ2RunsFeedTheDigestAsync()
	{
		// Arrange: the shared seed plus long-Z2 runs in the digest week and two matched baseline weeks
		await using var factory = await CreateFactoryAsync();
		using var client = CreateClient(factory);
		await SeedAsync(factory);
		await RollupSeed.AddActivitiesAsync(
			factory,
			LongZ2Run(new DateOnly(2026, 12, 8), 21000, 2.2m, 126),
			LongZ2Run(new DateOnly(2026, 11, 24), 20500, 2.17m, 130),
			LongZ2Run(new DateOnly(2026, 11, 17), 21500, 2.15m, 132));
		const string query = "?from=2026-11-02&to=2026-12-13";
		var options = factory.Services.GetRequiredService<IOptions<JsonOptions>>().Value.JsonSerializerOptions;

		// Act
		var data = await factory.Services.GetRequiredService<ExportService>().GetAsync(new DateOnly(2026, 11, 2), new DateOnly(2026, 12, 13), TestContext.Current.CancellationToken);

		// Assert: the export carries the same words as the route, longRun included
		JsonNode.DeepEquals(Serialize(data.Weekly, options), await GetJsonAsync(client, "/autonomics/api/weekly" + query)).ShouldBeTrue("weekly");
		data.Weekly.Digest.Select(o => o.Topic).ShouldBe([DigestTopic.LongRun]);
	}

	private static async Task SeedAsync(AutonomicsWebApplicationFactory factory)
	{
		DailyWellnessEntity[] days =
		[
			Day(0, d =>
			{
				d.RestingHrBpm = 48;
				d.MaxHrBpm = 171;
				d.BpSystolic = 118;
				d.BpDiastolic = 76;
				d.Spo2AvgPercent = 96.5m;
				d.Spo2LowestPercent = 91;
				d.Spo2SleepAvgPercent = 95.0m;
				d.RespirationWakingAvg = 14.5m;
				d.RespirationSleepAvg = 13.0m;
				d.ReadinessScore = 82;
				d.RecoveryTimeH = 12.5m;
				d.HrvLastNightMs = 61;
				d.Hrv7dAvgMs = 60;
				d.HrvStatus = "BALANCED";
				d.SleepScore = 78;
				d.SleepS = 26700;
				d.SleepDeepPercent = 18;
				d.SleepRemPercent = 22;
				d.SleepStressAvg = 14.0m;
				d.StressAvg = 27;
				d.BodyBatteryCharged = 71;
				d.BodyBatteryDrained = 63;
				d.Vo2Max = 52.0m;
				d.FitnessAge = 31.0m;
				d.LoadAerobicLow = 210.5m;
				d.LoadAerobicHigh = 305.0m;
				d.LoadAnaerobic = 0m;
				d.Acwr = 1.1m;
				d.TrainingStatus = 5;
				d.FitnessTrend = 3;
				d.Steps = 9800;
				d.VigorousMinutes = 25;
				d.ActiveKcal = 640.0m;
				d.BmrKcal = 1710.0m;
				d.HydrationMl = 2400.0m;
				d.SweatLossMl = 650.0m;
			}),
			Day(1, d =>
			{
				d.RestingHrBpm = 50;
				d.HrvLastNightMs = 55;
				d.HrvStatus = "LOW|ISH";
				d.SleepScore = 64;
				d.SleepS = 23400;
				d.ReadinessScore = 61;
				d.Vo2Max = 52.5m;
				d.TrainingStatus = 99;
				d.Steps = 0;
			}),
			Day(2, d =>
			{
				d.HrvLastNightMs = 63;
				d.SleepScore = 81;
				d.ReadinessScore = 90;
				d.BodyBatteryCharged = 0;
				d.Steps = 12100;
			}),
			Day(3, d => d.RestingHrBpm = 49),
			Day(5, d =>
			{
				d.HrvLastNightMs = 58;
				d.SleepScore = 70;
				d.SleepS = 25200;
				d.ReadinessScore = 74;
			}),
			Day(6, d => d.Steps = 4300),
		];
		await RollupSeed.AddWellnessAsync(factory, days);

		var threshold1 = Run(0, "threshold", 8.4m, 1800m, 4.7m, 210.04m, 1100m, 152, 171, 1805, 14.5m, 240, 1.6m, 3.2m, 120.5m);
		var threshold2 = Run(5, "threshold", 8.2m, 1740m, 4.7m, 205m, 1090m, 150, 169, 1500, 14.0m, 238, 1.65m, 2.9m, 118.0m);
		var trail = Run(1, "trail", 12.0m, 4500m, 2.7m, null, null, 140, 165, null, null, null, null, null, 95.0m);
		await RollupSeed.AddActivitiesAsync(factory, threshold2, trail, threshold1);

		var routine = "Full Body | A";
		var s1 = Session(0, routine, 3600m);
		var s2 = Session(2, routine, 3000m);
		var s3 = Session(4, routine, 2700m);
		await RollupSeed.AddActivitiesAsync(factory, s3, s1, s2);
		await RollupSeed.AddStrengthSetsAsync(
			factory,
			RollupSeed.StrengthSet(s1, 0, "Squat", 20m, 600m, sets: 3, reps: 30),
			RollupSeed.StrengthSet(s1, 1, "Pull Up", null, null, sets: 2, reps: 10),
			RollupSeed.StrengthSet(s1, 2, "Row | Cable", 35m, 700m, sets: 2, reps: 20),
			RollupSeed.StrengthSet(s2, 0, "Squat", 20m, 600m, sets: 3, reps: 30),
			RollupSeed.StrengthSet(s2, 1, "Pull Up", null, null, sets: 3, reps: 12),
			RollupSeed.StrengthSet(s3, 0, "Squat", 60m, 1800m, sets: 3, reps: 30),
			RollupSeed.StrengthSet(s3, 1, "Pull Up", null, null, sets: 2, reps: 8));

		var swim = RollupSeed.Activity(Monday.AddDays(3), "lap_swimming");
		swim.DistanceM = 1500m;
		swim.DurationS = 2400m;
		swim.MovingS = 2300m;
		swim.AvgSpeedMps = 0.8m;
		swim.AvgHrBpm = 128;
		swim.AerobicTe = 2.4m;
		swim.TrainingLoad = 55m;
		var hike = RollupSeed.Activity(Monday.AddDays(5), "hiking");
		hike.DistanceM = 6200m;
		hike.DurationS = 5400m;
		hike.ElevationGainM = 310m;
		hike.AvgHrBpm = 118;
		await RollupSeed.AddActivitiesAsync(factory, swim, hike);

		var scale = RollupSeed.Body(Monday.AddDays(1), 7, 0);
		scale.WeightKg = 80.6m;
		scale.Bmi = 24.1m;
		scale.BodyFatPercent = 18.2m;
		scale.SubcutaneousFatPercent = 15.0m;
		scale.FatFreeKg = 65.9m;
		scale.MuscleMassKg = 61.0m;
		scale.SkeletalMusclePercent = 44.0m;
		scale.BoneMassKg = 3.3m;
		scale.VisceralFat = 8m;
		scale.BodyWaterPercent = 55.5m;
		scale.ProteinPercent = 17.5m;
		scale.MetabolicAge = 33m;
		var tape = RollupSeed.Body(Monday.AddDays(2), 8, 0, "tape");
		tape.WaistCm = 86.5m;
		tape.AbdomenCm = 90.0m;
		tape.HipCm = 99.5m;
		tape.WaistHipRatio = 0.87m;
		tape.ChestCm = 101.0m;
		tape.BicepsLeftCm = 34.5m;
		tape.CalfRightCm = 38.0m;
		await RollupSeed.AddBodyAsync(factory, tape, scale);
	}

	private static DailyWellnessEntity Day(int offset, Action<DailyWellnessEntity> fill)
	{
		var row = RollupSeed.Day(Monday.AddDays(offset));
		fill(row);
		return row;
	}

	private static ActivityEntity Run(int offset, string workoutType, decimal km, decimal durationS, decimal speed, decimal? fastest1k, decimal? fastest5k, int avgHr, int maxHr, int? z4S, decimal? respiration, int? power, decimal? wPerBpm, decimal? decoupling, decimal load)
	{
		var run = RollupSeed.Activity(Monday.AddDays(offset), workoutType == "trail" ? "trail_running" : "running", workoutType);
		run.DistanceM = km * 1000m;
		run.DurationS = durationS;
		run.MovingS = durationS;
		run.AvgSpeedMps = speed;
		run.Fastest1kS = fastest1k;
		run.Fastest5kS = fastest5k;
		run.AvgHrBpm = avgHr;
		run.MaxHrBpm = maxHr;
		run.Z4S = z4S;
		run.AvgRespiration = respiration;
		run.AvgPowerW = power;
		run.WPerBpm = wPerBpm;
		run.DecouplingPercent = decoupling;
		run.TrainingLoad = load;
		return run;
	}

	private static ActivityEntity Session(int offset, string name, decimal durationS)
	{
		var activity = RollupSeed.Activity(Monday.AddDays(offset), "strength_training");
		activity.Name = name;
		activity.DurationS = durationS;
		activity.MovingS = durationS;
		activity.AvgHrBpm = 110 + offset;
		activity.MaxHrBpm = 140 + offset;
		activity.AnaerobicTe = 1.5m;
		activity.TrainingLoad = 40m + offset;
		return activity;
	}

	private static ActivityEntity LongZ2Run(DateOnly date, decimal distanceM, decimal avgSpeedMps, int avgHrBpm)
	{
		var run = RollupSeed.Activity(date, "running", "longZ2");
		run.DistanceM = distanceM;
		run.AvgSpeedMps = avgSpeedMps;
		run.AvgHrBpm = avgHrBpm;
		return run;
	}

	private static JsonNode? Serialize<T>(T part, JsonSerializerOptions options) => JsonNode.Parse(JsonSerializer.Serialize(part, options));

	private static string[] HeadingsOf(string text) => [.. text.Split('\n').Where(l => l.StartsWith("## ", StringComparison.Ordinal))];

	private static async Task<string> GetTextAsync(HttpClient client, string query)
	{
		using var response = await client.GetAsync(new Uri(Path + query, UriKind.Relative), TestContext.Current.CancellationToken);
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
	}

	private static async Task<JsonNode?> GetJsonAsync(HttpClient client, string path)
	{
		using var response = await client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);
		response.StatusCode.ShouldBe(HttpStatusCode.OK, path);
		return JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
	}

	private static async Task<string> VersionAsync(HttpClient client) =>
		(await GetJsonAsync(client, "/autonomics/api/status"))!["version"]!.GetValue<string>();

	private static HttpClient CreateClient(AutonomicsWebApplicationFactory factory) =>
		factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

	private async Task<AutonomicsWebApplicationFactory> CreateFactoryAsync()
	{
		var connection = await postgres.CreateDatabaseAsync();
		return new AutonomicsWebApplicationFactory(connection, new FakeTimeProvider(new DateTimeOffset(2026, 12, 10, 22, 3, 0, TimeSpan.Zero)));
	}
}
