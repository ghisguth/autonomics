using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

using Autonomics.Models;
using Autonomics.Projections;
using Autonomics.Storage;
using Autonomics.Testing;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;

using Npgsql;

using Shouldly;

using Xunit;

using static Autonomics.ComponentTests.RawSeed;

namespace Autonomics.ComponentTests;

/// <summary>The reprocess endpoint end to end: real Postgres (the shared fixture), invented payloads inserted directly, HTTP in and rows out.</summary>
public sealed class ReprocessComponentTests(PostgresFixture postgres)
{
	private const string ReprocessPath = "/autonomics/api/reprocess";
	private const long RunId = 90000000010;
	private const long StrengthId = 90000000011;

	private const string ProjectedAtSql =
		"SELECT string_agg(DISTINCT t, ',' ORDER BY t) FROM (SELECT to_char(projected_at AT TIME ZONE 'UTC', 'YYYY-MM-DD\"T\"HH24:MI:SS.US\"0Z\"') AS t FROM daily_wellness "
		+ "UNION ALL SELECT to_char(projected_at AT TIME ZONE 'UTC', 'YYYY-MM-DD\"T\"HH24:MI:SS.US\"0Z\"') FROM body_measurements "
		+ "UNION ALL SELECT to_char(projected_at AT TIME ZONE 'UTC', 'YYYY-MM-DD\"T\"HH24:MI:SS.US\"0Z\"') FROM activities "
		+ "UNION ALL SELECT to_char(projected_at AT TIME ZONE 'UTC', 'YYYY-MM-DD\"T\"HH24:MI:SS.US\"0Z\"') FROM strength_sets) x";

	private const string DerivedSnapshotSql =
		"SELECT concat_ws('|', "
		+ "(SELECT string_agg((to_jsonb(r) - 'projected_at')::text, ',' ORDER BY date) FROM daily_wellness r), "
		+ "(SELECT string_agg((to_jsonb(r) - 'projected_at')::text, ',' ORDER BY kind, measured_local, seq) FROM body_measurements r), "
		+ "(SELECT string_agg((to_jsonb(r) - 'projected_at')::text, ',' ORDER BY activity_id) FROM activities r), "
		+ "(SELECT string_agg((to_jsonb(r) - 'projected_at')::text, ',' ORDER BY activity_id, ordinal) FROM strength_sets r))";

	private static readonly DateOnly Day1 = new(2026, 3, 1);
	private static readonly DateOnly Day2 = new(2026, 3, 2);
	private static readonly DateOnly Day3 = new(2026, 3, 3);
	private static readonly DateOnly Day4 = new(2026, 3, 4);

	private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));

	[Fact]
	public async Task ReprocessDailyShouldProjectEveryRawDayAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await SeedThreeDaysAsync(connection);
		await UpsertRawAsync(connection, Day4, "floors", """{"floorsAscended": 4}""");
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);

		// Act
		using var response = await PostAsync(client, """{"scope":"daily"}""");

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = await ReadAsync(response);
		json["from"].ShouldBeNull();
		json["to"].ShouldBeNull();
		json["dailyWellnessRows"]!.GetValue<int>().ShouldBe(3);
		var rows = await ReadRowsAsync(connection);
		rows.Select(r => r.Date).ShouldBe([Day1, Day2, Day3]);
		var first = rows[0];
		first.RestingHr.ShouldBe(52);
		first.ReadinessScore.ShouldBe(71);
		first.RecoveryTimeH.ShouldBe(84.0m);
		first.Steps.ShouldBe(8000);
		first.SourceEndpoints.ShouldBe(["rhr_day", "stats_and_body", "training_readiness"]);
		rows[1].HydrationMl.ShouldBe(1500m);
		rows[1].RestingHr.ShouldBeNull();
		rows[2].SleepS.ShouldBe(27000);
		rows.ShouldAllBe(r => r.ProjectorVersion == 4 && r.ProjectedAt == _time.GetUtcNow());
	}

	[Fact]
	public async Task ReprocessDailyShouldBackfillStepGoalFromStatsAndBodyAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await UpsertRawAsync(connection, Day1, "stats_and_body", """{"totalSteps": 8000, "dailyStepGoal": 12000}""");
		await UpsertRawAsync(connection, Day2, "stats_and_body", """{"totalSteps": 9000}""");
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		using var reprocess = await PostAsync(client, """{"scope":"daily"}""");
		reprocess.StatusCode.ShouldBe(HttpStatusCode.OK);

		// Act
		using var response = await client.GetAsync(new Uri("/autonomics/api/wellness?from=2026-03-01&to=2026-03-02&metrics=steps,stepGoal", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
		var days = json["days"]!.AsArray();
		days.Count.ShouldBe(2);
		days[0]!["steps"]!.GetValue<int>().ShouldBe(8000);
		days[0]!["stepGoal"]!.GetValue<int>().ShouldBe(12000);
		days[1]!["steps"]!.GetValue<int>().ShouldBe(9000);
		days[1]!["stepGoal"].ShouldBeNull();
	}

	[Fact]
	public async Task ReprocessDailyShouldServeTheSampleTargetRangesOnTheWellnessApiAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		var date = new DateOnly(2026, 12, 6);
		var status = JsonNode.Parse(GarminSamples.Text("metrics", "training_status", "2026-12-06.json"))!;
		var hrv = JsonNode.Parse(GarminSamples.Text("metrics", "hrv", "2026-12-06.json"))!;
		await UpsertRawAsync(connection, date, "training_status", status.ToJsonString());
		await UpsertRawAsync(connection, date, "hrv", hrv.ToJsonString());
		var loads = status["mostRecentTrainingLoadBalance"]!["metricsTrainingLoadBalanceDTOMap"]!.AsObject().Single().Value!;
		var acute = status["mostRecentTrainingStatus"]!["latestTrainingStatusData"]!.AsObject().Single().Value!["acuteTrainingLoadDTO"]!;
		var baseline = hrv["hrvSummary"]!["baseline"]!;
		var expected = new SortedDictionary<string, JsonNode?>(StringComparer.Ordinal)
		{
			["loadAerobicLowTargetMin"] = loads["monthlyLoadAerobicLowTargetMin"],
			["loadAerobicLowTargetMax"] = loads["monthlyLoadAerobicLowTargetMax"],
			["loadAerobicHighTargetMin"] = loads["monthlyLoadAerobicHighTargetMin"],
			["loadAerobicHighTargetMax"] = loads["monthlyLoadAerobicHighTargetMax"],
			["loadAnaerobicTargetMin"] = loads["monthlyLoadAnaerobicTargetMin"],
			["loadAnaerobicTargetMax"] = loads["monthlyLoadAnaerobicTargetMax"],
			["loadBalanceFeedback"] = loads["trainingBalanceFeedbackPhrase"],
			["acuteLoad"] = acute["dailyTrainingLoadAcute"],
			["chronicLoad"] = acute["dailyTrainingLoadChronic"],
			["acuteLoadOptimalMin"] = acute["minTrainingLoadChronic"],
			["acuteLoadOptimalMax"] = acute["maxTrainingLoadChronic"],
			["acwrStatus"] = acute["acwrStatus"],
			["hrvBaselineLowUpperMs"] = baseline["lowUpper"],
			["hrvBaselineBalancedLowMs"] = baseline["balancedLow"],
			["hrvBaselineBalancedUpperMs"] = baseline["balancedUpper"],
		};
		expected.Values.ShouldAllBe(v => v != null);
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		using var reprocess = await PostAsync(client, """{"scope":"daily"}""");
		reprocess.StatusCode.ShouldBe(HttpStatusCode.OK);

		// Act
		using var response = await client.GetAsync(new Uri("/autonomics/api/wellness?from=2026-12-06&to=2026-12-06&metrics=" + string.Join(',', expected.Keys), UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
		json["metrics"]!.AsArray().Select(n => n!.GetValue<string>()).ToList().ShouldBe([.. expected.Keys]);
		var served = json["days"]![0]!.AsObject();
		foreach (var (key, value) in expected)
		{
			JsonNode.DeepEquals(served[key], value).ShouldBeTrue(key);
		}

		served["acwr"].ShouldBeNull();
	}

	[Fact]
	public async Task ReprocessShouldReplaceAChangedDayAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await SeedThreeDaysAsync(connection);
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		using var first = await PostAsync(client, "{}");
		_time.Advance(TimeSpan.FromHours(1));
		await UpsertRawAsync(connection, Day1, "rhr_day", RestingHr(48));
		await UpsertRawAsync(connection, Day2, "hydration", """{"valueInML": 2500}""");
		await DeleteRawAsync(connection, Day3);

		// Act
		using var second = await PostAsync(client, """{"from":"2026-03-02","to":"2026-03-03"}""");

		// Assert
		first.StatusCode.ShouldBe(HttpStatusCode.OK);
		second.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = await ReadAsync(second);
		json["from"]!.GetValue<string>().ShouldBe("2026-03-02");
		json["to"]!.GetValue<string>().ShouldBe("2026-03-03");
		json["dailyWellnessRows"]!.GetValue<int>().ShouldBe(1);
		var rows = await ReadRowsAsync(connection);
		rows.Select(r => r.Date).ShouldBe([Day1, Day2]);
		rows[0].RestingHr.ShouldBe(52);
		rows[1].HydrationMl.ShouldBe(2500m);
		rows[1].ProjectedAt.ShouldBe(_time.GetUtcNow());
	}

	[Fact]
	public async Task ReprocessTwiceShouldGiveIdenticalRowsAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await SeedThreeDaysAsync(connection);
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);

		// Act
		using var first = await PostAsync(client, "{}");
		var before = await HashRowsAsync(connection);
		_time.Advance(TimeSpan.FromHours(1));
		using var second = await PostAsync(client, "{}");
		var after = await HashRowsAsync(connection);

		// Assert
		first.StatusCode.ShouldBe(HttpStatusCode.OK);
		second.StatusCode.ShouldBe(HttpStatusCode.OK);
		after.ShouldBe(before);
		(await ReadRowsAsync(connection)).ShouldAllBe(r => r.ProjectedAt == _time.GetUtcNow());
	}

	[Fact]
	public async Task ReprocessRunsAtTheSameTimeShouldNotCollideAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await SeedThreeDaysAsync(connection);
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);

		// Act
		var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => PostAsync(client, "{}")));

		// Assert
		try
		{
			responses.ShouldAllBe(r => r.StatusCode == HttpStatusCode.OK);
			(await ReadRowsAsync(connection)).Count.ShouldBe(3);
		}
		finally
		{
			foreach (var response in responses)
			{
				response.Dispose();
			}
		}
	}

	[Theory]
	[InlineData("""{"from":"2026-03-04","to":"2026-03-01"}""")]
	[InlineData("""{"scope":"weekly"}""")]
	[InlineData("""{"scope":7}""")]
	[InlineData("""{"scope":0}""")]
	[InlineData("""{"from":"1899-12-31"}""")]
	[InlineData("""{"to":"9999-12-31"}""")]
	[InlineData("""{"from":"2200-12-31","to":"2201-01-01"}""")]
	[InlineData("""{"from":"1899-12-31","to":"2026-03-01"}""")]
	public async Task ReprocessShouldRejectAnInvalidRequestAsync(string body)
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await SeedThreeDaysAsync(connection);
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);

		// Act
		using var response = await PostAsync(client, body);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
		response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
		(await ReadRowsAsync(connection)).ShouldBeEmpty();
	}

	[Theory]
	[InlineData("""{"from":"1900-01-01","to":"2200-12-31"}""")]
	[InlineData("""{"from":"1900-01-01"}""")]
	[InlineData("""{"to":"2200-12-31"}""")]
	public async Task ReprocessShouldAcceptTheInclusiveYearBoundsAsync(string body)
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await SeedThreeDaysAsync(connection);
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);

		// Act
		using var response = await PostAsync(client, body);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
	}

	[Theory]
	[InlineData("")]
	[InlineData("{}")]
	public async Task ReprocessShouldTreatAnEmptyBodyAsEverythingAsync(string body)
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await SeedThreeDaysAsync(connection);
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);

		// Act
		using var response = await PostAsync(client, body);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await ReadAsync(response))["dailyWellnessRows"]!.GetValue<int>().ShouldBe(3);
		(await ReadRowsAsync(connection)).Count.ShouldBe(3);
	}

	[Fact]
	public async Task ReprocessWithoutADatabaseShouldReturn503Async()
	{
		// Arrange
		await using var factory = AutonomicsWebApplicationFactory.WithoutDatabase();
		using var client = CreateClient(factory);

		// Act
		using var response = await PostAsync(client, """{"scope":"daily"}""");

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
		response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
	}

	[Fact]
	public async Task ReprocessShouldAnswerAnyOtherFailureAsAGenericProblemAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var inner = new AutonomicsWebApplicationFactory(connection, _time);
		await using var factory = inner.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
		{
			services.RemoveAll<ReprocessService>();
			services.AddSingleton(sp => new ReprocessService(sp.GetRequiredService<IDbContextFactory<AutonomicsDbContext>>(), sp.GetRequiredService<TimeProvider>(), [new PlainFailureProjection()]));
		}));
		using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

		// Act
		using var response = await PostAsync(client, "{}");

		// Assert
		var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
		response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
		response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
		body.ShouldNotContain("reprocess-integrity");
		body.ShouldNotContain("plain failure");
	}

	// passes-at-base: the single-scope projections already rebuild identical rows; this pins it across real blob storage, and the rollback test below is the red one.
	[Fact]
	public async Task FullReprocessShouldRebuildIdenticalRowsAfterWipingEveryDerivedTableAsync()
	{
		// Arrange
		var main = await postgres.CreateDatabaseAsync();
		var blobs = await postgres.CreateBlobDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(main, _time, blobs);
		var harness = new FullHarness(main, blobs, factory);
		using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
		await SeedEverythingAsync(client, harness);
		using var first = await PostAsync(client, "{}");
		var snapshot = await SnapshotDerivedAsync(harness.Main);
		var raw = await SnapshotRawAsync(harness);
		await TestSql.ExecuteAsync(harness.Main, "TRUNCATE daily_wellness, body_measurements, activities, strength_sets");
		_time.Advance(TimeSpan.FromHours(2));

		// Act
		using var second = await PostAsync(client, "{}");

		// Assert
		first.StatusCode.ShouldBe(HttpStatusCode.OK);
		second.StatusCode.ShouldBe(HttpStatusCode.OK);
		var counts = await ReadAsync(second);
		counts.ToJsonString().ShouldBe((await ReadAsync(first)).ToJsonString());
		counts["dailyWellnessRows"]!.GetValue<int>().ShouldBe(4);
		counts["bodyMeasurementRows"]!.GetValue<int>().ShouldBeGreaterThan(0);
		counts["activityRows"]!.GetValue<int>().ShouldBe(2);
		(await SnapshotDerivedAsync(harness.Main)).ShouldBe(snapshot);
		(await SnapshotRawAsync(harness)).ShouldBe(raw);
		(await ReadProjectedAtAsync(harness.Main)).ShouldBe([_time.GetUtcNow().UtcDateTime.ToString("O", CultureInfo.InvariantCulture)]);
	}

	[Fact]
	public async Task FullReprocessShouldRollBackEveryScopeWhenAFitFileIsCorruptAsync()
	{
		// Arrange
		var main = await postgres.CreateDatabaseAsync();
		var blobs = await postgres.CreateBlobDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(main, _time, blobs);
		var harness = new FullHarness(main, blobs, factory);
		using var client = CreateClient(factory);
		await SeedEverythingAsync(client, harness);
		using var first = await PostAsync(client, "{}");
		var snapshot = await SnapshotDerivedAsync(harness.Main);
		var projectedAt = await ReadProjectedAtAsync(harness.Main);
		await UpsertRawAsync(harness.Main, Day1, "rhr_day", RestingHr(40));
		var garbage = Encoding.UTF8.GetBytes("not a zip");
		var garbageSha = Convert.ToHexStringLower(SHA256.HashData(garbage));
		await TestSql.ExecuteAsync(harness.Blobs, $"UPDATE activity_fit_blobs SET zip_bytes = '\\x{Convert.ToHexStringLower(garbage)}', sha256 = '{garbageSha}' WHERE activity_id = {StrengthId}");
		await TestSql.ExecuteAsync(harness.Main, $"UPDATE garmin_activity_raw SET fit_sha256 = '{garbageSha}' WHERE activity_id = {StrengthId}");
		_time.Advance(TimeSpan.FromHours(2));

		// Act
		using var second = await PostAsync(client, "{}");

		// Assert
		first.StatusCode.ShouldBe(HttpStatusCode.OK);
		second.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
		second.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
		var problem = await ReadAsync(second);
		problem["type"]!.GetValue<string>().ShouldBe("urn:autonomics:problem:reprocess-integrity");
		problem["detail"]!.GetValue<string>().ShouldContain(StrengthId.ToString(CultureInfo.InvariantCulture));
		(await SnapshotDerivedAsync(harness.Main)).ShouldBe(snapshot);
		(await ReadProjectedAtAsync(harness.Main)).ShouldBe(projectedAt);
	}

	[Fact]
	public async Task ReplacedProfileShouldChangeZoneSecondsOnReprocessAsync()
	{
		// Arrange
		var main = await postgres.CreateDatabaseAsync();
		var blobs = await postgres.CreateBlobDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(main, _time, blobs);
		var harness = new FullHarness(main, blobs, factory);
		using var client = CreateClient(factory);
		await TestSql.ExecuteAsync(main, "INSERT INTO hr_zone_profiles (valid_from, max_hr_bpm, resting_hr_bpm, z1_floor, z2_floor, z3_floor, z4_floor, z5_floor, method) VALUES ('2000-01-01', 190, 50, 95, 114, 133, 152, 171, 'percent_max')");
		await SeedActivityAsync(harness.Main, harness.Factory, RunId);
		const string zonesSql = "SELECT concat_ws(',', zone_profile_id, z1_s, z2_s, z3_s, z4_s, z5_s) FROM activities WHERE activity_id = 90000000010";
		using var first = await PostAsync(client, """{"scope":"activities"}""");
		var before = await ScalarAsync(main, zonesSql);
		var profileId = await ScalarAsync(main, "SELECT id::text FROM hr_zone_profiles WHERE valid_from = '2000-01-01'");
		using var replacement = new StringContent("""{"validFrom":"2000-01-01","method":"percentMax","maxHrBpm":150,"restingHrBpm":50}""", Encoding.UTF8, "application/json");

		// Act
		using var put = await client.PutAsync(new Uri("/autonomics/api/settings/hr-zones/2000-01-01", UriKind.Relative), replacement, TestContext.Current.CancellationToken);
		using var second = await PostAsync(client, """{"scope":"activities","from":"2000-01-01"}""");

		// Assert
		first.StatusCode.ShouldBe(HttpStatusCode.OK);
		put.StatusCode.ShouldBe(HttpStatusCode.OK);
		second.StatusCode.ShouldBe(HttpStatusCode.OK);
		before.ShouldStartWith(profileId + ",");
		var after = await ScalarAsync(main, zonesSql);
		after.ShouldStartWith(profileId + ",");
		after.ShouldNotBe(before);
	}

	// passes-at-base: rename only (OnReprocess to OnDelete); the delete reprocesses its range, unchanged
	[Fact]
	public async Task DeletedProfileShouldNullZoneProfileIdOnDeleteAsync()
	{
		// Arrange
		var main = await postgres.CreateDatabaseAsync();
		var blobs = await postgres.CreateBlobDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(main, _time, blobs);
		var harness = new FullHarness(main, blobs, factory);
		using var client = CreateClient(factory);
		await TestSql.ExecuteAsync(main, "INSERT INTO hr_zone_profiles (valid_from, max_hr_bpm, resting_hr_bpm, z1_floor, z2_floor, z3_floor, z4_floor, z5_floor, method) VALUES ('2000-01-01', 190, 50, 95, 114, 133, 152, 171, 'percent_max')");
		await SeedActivityAsync(harness.Main, harness.Factory, RunId);
		using var projected = await PostAsync(client, """{"scope":"activities"}""");
		projected.StatusCode.ShouldBe(HttpStatusCode.OK);
		const string zonesSql = "SELECT concat_ws(',', zone_profile_id, z1_s, z2_s, z3_s, z4_s, z5_s) FROM activities WHERE activity_id = 90000000010";
		var profileId = await ScalarAsync(main, "SELECT id::text FROM hr_zone_profiles WHERE valid_from = '2000-01-01'");
		var before = await ScalarAsync(main, zonesSql);
		before.ShouldStartWith(profileId + ",");

		// Act: the delete releases the foreign key and reprocesses the range inside the request.
		using var response = await client.DeleteAsync(new Uri("/autonomics/api/settings/hr-zones/2000-01-01", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert: the activity survives with no profile and no zone seconds; the profile row is gone.
		response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
		(await ScalarAsync(main, zonesSql)).ShouldBe(string.Empty);
		(await ScalarAsync(main, "SELECT count(*)::text FROM activities WHERE activity_id = 90000000010")).ShouldBe("1");
		(await ScalarAsync(main, "SELECT count(*)::text FROM hr_zone_profiles")).ShouldBe("0");
	}

	// passes-at-base: rename only (OnReprocess to OnDelete); the delete reprocesses its range, unchanged
	[Fact]
	public async Task DeletedProfileShouldFallBackToTheOlderProfileOnDeleteAsync()
	{
		// Arrange
		var main = await postgres.CreateDatabaseAsync();
		var blobs = await postgres.CreateBlobDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(main, _time, blobs);
		var harness = new FullHarness(main, blobs, factory);
		using var client = CreateClient(factory);
		await TestSql.ExecuteAsync(main, "INSERT INTO hr_zone_profiles (valid_from, max_hr_bpm, resting_hr_bpm, z1_floor, z2_floor, z3_floor, z4_floor, z5_floor, method) VALUES ('2000-01-01', 190, 50, 95, 114, 133, 152, 171, 'percent_max')");
		await SeedActivityAsync(harness.Main, harness.Factory, RunId);
		using var olderOnly = await PostAsync(client, """{"scope":"activities"}""");
		olderOnly.StatusCode.ShouldBe(HttpStatusCode.OK);
		const string zonesSql = "SELECT concat_ws(',', zone_profile_id, z1_s, z2_s, z3_s, z4_s, z5_s) FROM activities WHERE activity_id = 90000000010";
		var olderId = await ScalarAsync(main, "SELECT id::text FROM hr_zone_profiles WHERE valid_from = '2000-01-01'");
		var before = await ScalarAsync(main, zonesSql);
		before.ShouldStartWith(olderId + ",");
		await TestSql.ExecuteAsync(main, "INSERT INTO hr_zone_profiles (valid_from, max_hr_bpm, resting_hr_bpm, z1_floor, z2_floor, z3_floor, z4_floor, z5_floor, method) VALUES ('2020-01-01', 150, 40, 75, 90, 105, 120, 135, 'percent_max')");
		using var newer = await PostAsync(client, """{"scope":"activities"}""");
		newer.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await ScalarAsync(main, zonesSql)).ShouldNotBe(before);

		// Act: deleting the newer profile reprocesses its range, and the older profile takes over.
		using var response = await client.DeleteAsync(new Uri("/autonomics/api/settings/hr-zones/2020-01-01", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
		(await ScalarAsync(main, zonesSql)).ShouldBe(before);
	}

	private static async Task<string> ScalarAsync(string connection, string sql) => (string)(await TestSql.ScalarAsync(connection, sql))!;

	private static async Task<List<string>> ReadProjectedAtAsync(string connection)
	{
		var text = await ScalarAsync(connection, ProjectedAtSql);
		return [.. text.Split(',')];
	}

	private static Task<string> SnapshotDerivedAsync(string connection) => ScalarAsync(connection, DerivedSnapshotSql);

	private static async Task<string> SnapshotRawAsync(FullHarness harness) => await ScalarAsync(
		harness.Main,
		"SELECT concat_ws('|', (SELECT md5(string_agg(r::text, ',' ORDER BY date, endpoint)) FROM garmin_daily_raw r), (SELECT md5(string_agg(r::text, ',' ORDER BY activity_id)) FROM garmin_activity_raw r), (SELECT md5(string_agg(r::text, ',' ORDER BY id)) FROM fitindex_uploads r))")
		+ "|" + await ScalarAsync(harness.Blobs, "SELECT md5(string_agg(r::text, ',' ORDER BY activity_id)) FROM activity_fit_blobs r");

	private static async Task SeedEverythingAsync(HttpClient client, FullHarness harness)
	{
		var token = TestContext.Current.CancellationToken;
		await SeedThreeDaysAsync(harness.Main);
		await UpsertRawAsync(harness.Main, Day4, "floors", """{"floorsAscended": 4}""");
		await UpsertRawAsync(harness.Main, Day4, "hydration", """{"valueInML": 900}""");
		await UploadAsync(client, Utf8WithBom(string.Join('\n', [ScaleHeader, Scale("03/01/2026, 07:10:00", "82"), Scale("03/02/2026, 07:05:00", "81.5")]) + "\n"));
		await UploadAsync(client, Utf8WithBom(string.Join('\n', [TapeHeader, Tape("03/01/2026, 07:10:00", "38.5")]) + "\n"));
		await TestSql.ExecuteAsync(
			harness.Main,
			"INSERT INTO hr_zone_profiles (valid_from, max_hr_bpm, resting_hr_bpm, z1_floor, z2_floor, z3_floor, z4_floor, z5_floor, method) VALUES ('2026-01-01', 190, 50, 95, 114, 133, 152, 171, 'percent_max')");
		var settings = (await client.GetFromJsonAsync<JsonObject>(new Uri("/autonomics/api/settings", UriKind.Relative), token))!;
		settings["runClassification"] = JsonNode.Parse("""{"rules":[{"name":"Hilly","workoutType":"trail","minElevationGainMPerKm":5}]}""");
		using var body = new StringContent(settings.ToJsonString(), Encoding.UTF8, "application/json");
		using var put = await client.PutAsync(new Uri("/autonomics/api/settings", UriKind.Relative), body, token);
		put.EnsureSuccessStatusCode();
		foreach (var id in new[] { RunId, StrengthId })
		{
			await SeedActivityAsync(harness.Main, harness.Factory, id);
		}
	}

	private static string RestingHr(int value) =>
		"""{"allMetrics":{"metricsMap":{"WELLNESS_RESTING_HEART_RATE":[{"value":""" + $"{value}.0" + "}]}}}";

	private static HttpClient CreateClient(AutonomicsWebApplicationFactory factory) =>
		factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

	private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string body)
	{
		using var content = new StringContent(body, Encoding.UTF8, "application/json");
		return await client.PostAsync(new Uri(ReprocessPath, UriKind.Relative), content, TestContext.Current.CancellationToken);
	}

	private static async Task<JsonObject> ReadAsync(HttpResponseMessage response) =>
		(await response.Content.ReadFromJsonAsync<JsonObject>(TestContext.Current.CancellationToken))!;

	private static async Task SeedThreeDaysAsync(string connection)
	{
		// The readiness list is oldest first: the projector must take the entry with the greatest timestamp.
		await UpsertRawAsync(connection, Day1, "rhr_day", RestingHr(52));
		await UpsertRawAsync(
			connection,
			Day1,
			"training_readiness",
			"""[{"timestamp":"2026-03-01T06:00:00.0","score":40,"recoveryTime":1234},{"timestamp":"2026-03-01T14:00:00.0","score":71,"recoveryTime":5040}]""");
		await UpsertRawAsync(connection, Day1, "stats_and_body", """{"totalSteps": 8000}""");
		await UpsertRawAsync(connection, Day2, "hydration", """{"valueInML": 1500}""");
		await UpsertRawAsync(connection, Day3, "sleep", """{"dailySleepDTO":{"sleepTimeSeconds":27000}}""");
	}

	private static async Task DeleteRawAsync(string connection, DateOnly date)
	{
		await using var source = new NpgsqlConnection(connection);
		await source.OpenAsync(TestContext.Current.CancellationToken);
		await using var command = new NpgsqlCommand("DELETE FROM garmin_daily_raw WHERE date = @date", source);
		command.Parameters.AddWithValue("date", date);
		await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
	}

	private static async Task<string> HashRowsAsync(string connection)
	{
		await using var source = new NpgsqlConnection(connection);
		await source.OpenAsync(TestContext.Current.CancellationToken);
		await using var command = new NpgsqlCommand("SELECT md5(string_agg((to_jsonb(d) - 'projected_at')::text, ',' ORDER BY date)) FROM daily_wellness d", source);
		return (string)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
	}

	private static async Task<List<WellnessRow>> ReadRowsAsync(string connection)
	{
		await using var source = new NpgsqlConnection(connection);
		await source.OpenAsync(TestContext.Current.CancellationToken);
		await using var command = new NpgsqlCommand(
			"SELECT date, resting_hr_bpm, readiness_score, recovery_time_h, steps, hydration_ml, sleep_s, source_endpoints, projector_version, projected_at FROM daily_wellness ORDER BY date",
			source);
		await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
		var rows = new List<WellnessRow>();
		while (await reader.ReadAsync(TestContext.Current.CancellationToken))
		{
			var token = TestContext.Current.CancellationToken;
			rows.Add(new WellnessRow(
				await reader.GetFieldValueAsync<DateOnly>(0, token),
				await reader.GetFieldValueAsync<int?>(1, token),
				await reader.GetFieldValueAsync<int?>(2, token),
				await reader.GetFieldValueAsync<decimal?>(3, token),
				await reader.GetFieldValueAsync<int?>(4, token),
				await reader.GetFieldValueAsync<decimal?>(5, token),
				await reader.GetFieldValueAsync<int?>(6, token),
				await reader.GetFieldValueAsync<string[]>(7, token),
				await reader.GetFieldValueAsync<int>(8, token),
				await reader.GetFieldValueAsync<DateTimeOffset>(9, token)));
		}

		return rows;
	}

	private sealed record WellnessRow(
		DateOnly Date,
		int? RestingHr,
		int? ReadinessScore,
		decimal? RecoveryTimeH,
		int? Steps,
		decimal? HydrationMl,
		int? SleepS,
		string[] SourceEndpoints,
		int ProjectorVersion,
		DateTimeOffset ProjectedAt);

	private sealed class PlainFailureProjection : IProjection
	{
		public ReprocessScope Scope => ReprocessScope.Daily;

		public Task<int> ReprocessAsync(AutonomicsDbContext context, DateOnly? fromDate, DateOnly? toDate, DateTimeOffset projectedAt, CancellationToken cancellationToken) => throw new InvalidOperationException("plain failure");
	}

	private sealed record FullHarness(string Main, string Blobs, AutonomicsWebApplicationFactory Factory);
}
