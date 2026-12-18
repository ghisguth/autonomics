using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Autonomics.Garmin.Fit;
using Autonomics.Models;
using Autonomics.Storage;
using Autonomics.Storage.Entities;
using Autonomics.Testing;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Npgsql;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

/// <summary>
/// The activities and strength_sets projection end to end over the two committed sample activities: real Postgres (the shared fixture),
/// the zips in the in-memory blob factory, HTTP in and rows out. Expected values are read from the sample files, never typed here.
/// </summary>
public sealed class ActivitiesComponentTests(PostgresFixture postgres)
{
	private const string SettingsPath = "/autonomics/api/settings";
	private const string ReprocessPath = "/autonomics/api/reprocess";
	private const long RunId = 90000000010;
	private const long StrengthId = 90000000011;

	private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));

	[Fact]
	public async Task ReprocessActivitiesShouldProjectTheSamplesAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		await SeedProfileAsync(connection);
		await SeedAsync(connection, factory, RunId);
		await SeedAsync(connection, factory, StrengthId);

		// Act
		using var response = await PostAsync(client, """{"scope":"activities"}""");

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = await ReadAsync(response);
		json["activityRows"]!.GetValue<int>().ShouldBe(2);
		json["dailyWellnessRows"].ShouldBeNull();
		var rows = await ReadActivitiesAsync(connection);
		rows.Select(r => r.ActivityId).ShouldBe([RunId, StrengthId]);

		var runMeta = ReadMeta(RunId);
		var run = rows[0];
		run.TypeKey.ShouldBe(runMeta.GetProperty("activityType").GetProperty("typeKey").GetString());
		run.Name.ShouldBe(runMeta.GetProperty("activityName").GetString());
		run.StartTimeLocal.ShouldBe(DateTime.Parse(runMeta.GetProperty("startTimeLocal").GetString()!, CultureInfo.InvariantCulture));
		run.Date.ShouldBe(DateOnly.FromDateTime(run.StartTimeLocal));
		run.DistanceM.ShouldBe(Number(runMeta, "distance"));
		run.DurationS.ShouldBe(Number(runMeta, "duration"));
		run.MovingS.ShouldBe(Number(runMeta, "movingDuration"));
		run.ElevationGainM.ShouldBe(Number(runMeta, "elevationGain"));
		run.AvgSpeedMps.ShouldBe(Number(runMeta, "averageSpeed"));
		run.TrainingLoad.ShouldBe(Number(runMeta, "activityTrainingLoad"));
		run.AerobicTe.ShouldBe(Number(runMeta, "aerobicTrainingEffect"));
		run.AnaerobicTe.ShouldBe(Number(runMeta, "anaerobicTrainingEffect"));
		run.AvgRespiration.ShouldBe(Number(runMeta, "avgRespirationRate"));
		run.AvgHrBpm.ShouldBe((int)Math.Round(runMeta.GetProperty("averageHR").GetDouble()));
		run.MaxHrBpm.ShouldBe((int)Math.Round(runMeta.GetProperty("maxHR").GetDouble()));
		run.AvgPowerW.ShouldBe((int)Math.Round(runMeta.GetProperty("avgPower").GetDouble()));
		run.WPerBpm.ShouldNotBeNull();
		run.Fastest1kS.ShouldNotBeNull();
		Math.Abs(run.Fastest1kS.Value - (decimal)runMeta.GetProperty("fastestSplit_1000").GetDouble()).ShouldBeLessThanOrEqualTo(0.05m);
		run.FitSha256.ShouldBe(Sha(ReadZip(RunId)));
		run.FitVersion.ShouldBe(4);
		run.HrSource.ShouldBe(ExpectedHrSource(RunId));
		run.ZoneProfileId.ShouldNotBeNull();
		run.Zones.ShouldAllBe(z => z != null);
		run.ProjectorVersion.ShouldBe(4);
		run.WorkoutType.ShouldBe("other");
		run.WorkoutRule.ShouldBeNull();
		run.ProjectedAt.ShouldBe(_time.GetUtcNow());

		var strength = rows[1];
		strength.TypeKey.ShouldBe("strength_training");
		strength.WorkoutType.ShouldBeNull();
		strength.WorkoutRule.ShouldBeNull();
		strength.DistanceM.ShouldBe(0m);
		strength.HrSource.ShouldBe(ExpectedHrSource(StrengthId));
		strength.Zones.ShouldAllBe(z => z != null);
		rows.ShouldAllBe(r => r.ZoneProfileId != null == (r.Zones[0] != null));
		var profileId = await ReadProfileIdAsync(connection);
		foreach (var row in rows)
		{
			row.ZoneProfileId.ShouldBe(profileId);
			var expected = FitScalarExtractor.Extract(ReadZip(row.ActivityId), SeededProfile(profileId), 162, 390).ShouldNotBeNull();
			row.ZoneProfileId.ShouldBe(expected.ZoneProfileId);
			row.Zones.ShouldBe([expected.Z1S, expected.Z2S, expected.Z3S, expected.Z4S, expected.Z5S]);
			row.DecouplingPercent.ShouldBe(expected.DecouplingPercent);
			row.Fastest5kS.ShouldBe(expected.Fastest5kS);
		}

		strength.Fastest1kS.ShouldBeNull();

		var sets = await ReadSetsAsync(connection);
		var entries = ReadMeta(StrengthId).GetProperty("summarizedExerciseSets").EnumerateArray().ToList();
		sets.Select(s => (s.ActivityId, s.Ordinal)).ShouldBe(Enumerable.Range(0, entries.Count).Select(i => (StrengthId, i)));
		for (var n = 0; n < entries.Count; n++)
		{
			var entry = entries[n];
			var category = entry.TryGetProperty("category", out var c) ? c.GetString() : null;
			var subCategory = entry.TryGetProperty("subCategory", out var sc) ? sc.GetString() : null;
			sets[n].Category.ShouldBe(category);
			sets[n].SubCategory.ShouldBe(subCategory);
			sets[n].Exercise.ShouldBe(ExerciseName(subCategory ?? category));
			sets[n].Sets.ShouldBe(entry.GetProperty("sets").GetInt32());
			sets[n].Reps.ShouldBe(entry.GetProperty("reps").GetInt32());
			sets[n].MaxWeightKg.ShouldBe(Kilograms(entry, "maxWeight"));
			sets[n].VolumeKg.ShouldBe(Kilograms(entry, "volume"));
		}

		sets.ShouldAllBe(s => s.ProjectorVersion == 4 && s.ProjectedAt == _time.GetUtcNow());
	}

	[Fact]
	public async Task ReprocessActivitiesShouldTakeTheFastestSplitsFromTheFitWhenTheMetaHasNoneAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		await SeedAsync(connection, factory, RunId, 201, new DateTime(2026, 11, 22, 13, 13, 16, DateTimeKind.Unspecified), withoutSplits: true);

		// Act
		using var response = await PostAsync(client, """{"scope":"activities"}""");

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var row = (await ReadActivitiesAsync(connection)).ShouldHaveSingleItem();
		var expected = FitScalarExtractor.Extract(ReadZip(RunId), null, 162, 390).ShouldNotBeNull();
		expected.Fastest1kS.ShouldNotBeNull();
		expected.Fastest5kS.ShouldNotBeNull();
		row.Fastest1kS.ShouldBe(expected.Fastest1kS);
		row.Fastest5kS.ShouldBe(expected.Fastest5kS);
	}

	[Fact]
	public async Task ReprocessActivitiesShouldClassifyTheRunWithTheSavedRulesWhenTheRulesAreSavedAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		await SeedAsync(connection, factory, RunId);
		await SeedAsync(connection, factory, StrengthId);
		using var first = await PostAsync(client, """{"scope":"activities"}""");
		var before = await ReadActivitiesAsync(connection);
		var settings = await ReadAsync(await client.GetAsync(new Uri(SettingsPath, UriKind.Relative), TestContext.Current.CancellationToken));
		settings["runClassification"] = JsonNode.Parse("""{"rules":[{"name":"Hilly","workoutType":"trail","minElevationGainMPerKm":5},{"name":"Everything","workoutType":"sprint"}]}""");

		// Act
		using var body = new StringContent(settings.ToJsonString(), Encoding.UTF8, "application/json");
		using var put = await client.PutAsync(new Uri(SettingsPath, UriKind.Relative), body, TestContext.Current.CancellationToken);
		var reprojected = await ReadActivitiesAsync(connection);
		using var second = await PostAsync(client, """{"scope":"activities"}""");
		var after = await ReadActivitiesAsync(connection);

		// Assert
		put.StatusCode.ShouldBe(HttpStatusCode.OK);
		before.Select(r => (r.WorkoutType, r.WorkoutRule)).ShouldBe([("other", null), (null, null)]);
		var gain = Number(ReadMeta(RunId), "elevationGain") / (Number(ReadMeta(RunId), "distance") / 1000m);
		gain.ShouldBeGreaterThanOrEqualTo(5m);
		reprojected.Select(r => (r.WorkoutType, r.WorkoutRule)).ShouldBe([("trail", "Hilly"), (null, null)]);
		after.Select(r => (r.WorkoutType, r.WorkoutRule)).ShouldBe(reprojected.Select(r => (r.WorkoutType, r.WorkoutRule)));
	}

	[Fact]
	public async Task ActivitiesShouldRefuseAWorkoutTypeThatIsNotAWireNameAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		await SeedAsync(connection, factory, RunId);
		using var response = await PostAsync(client, """{"scope":"activities"}""");
		await using var source = new NpgsqlConnection(connection);
		await source.OpenAsync(TestContext.Current.CancellationToken);
		await using var command = new NpgsqlCommand("UPDATE activities SET workout_type = 'long_z2'", source);

		// Act
		var failure = await Should.ThrowAsync<PostgresException>(() => command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken));

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		failure.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
	}

	[Fact]
	public async Task ReprocessActivitiesTwiceShouldGiveIdenticalRowsAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		await SeedProfileAsync(connection);
		await SeedAsync(connection, factory, RunId);
		await SeedAsync(connection, factory, StrengthId);
		using var first = await PostAsync(client, """{"scope":"activities"}""");
		var before = await HashRowsAsync(connection);
		_time.Advance(TimeSpan.FromHours(1));

		// Act
		using var second = await PostAsync(client, """{"scope":"activities"}""");

		// Assert
		(await ReadAsync(second))["activityRows"]!.GetValue<int>().ShouldBe(2);
		(await HashRowsAsync(connection)).ShouldBe(before);
	}

	[Fact]
	public async Task ReprocessWithoutAScopeShouldFillActivityRowsAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		await SeedAsync(connection, factory, StrengthId);

		// Act
		using var response = await PostAsync(client, "{}");

		// Assert
		var json = await ReadAsync(response);
		json["activityRows"]!.GetValue<int>().ShouldBe(1);
		var row = (await ReadActivitiesAsync(connection)).ShouldHaveSingleItem();
		row.HrSource.ShouldBe(ExpectedHrSource(StrengthId));
		row.ZoneProfileId.ShouldBeNull();
		row.Zones.ShouldAllBe(z => z == null);
	}

	[Fact]
	public async Task ReprocessActivitiesShouldLeaveTheProfileAndZonesNullWhenNoProfileIsInForceYetAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		await SeedProfileAsync(connection, "2027-01-01");
		await SeedAsync(connection, factory, RunId);

		// Act
		using var response = await PostAsync(client, """{"scope":"activities"}""");

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var row = (await ReadActivitiesAsync(connection)).ShouldHaveSingleItem();
		row.ZoneProfileId.ShouldBeNull();
		row.Zones.ShouldAllBe(z => z == null);
		row.HrSource.ShouldBe(ExpectedHrSource(RunId));
	}

	[Fact]
	public async Task ReprocessActivitiesShouldIncludeTheLateToDayAndExcludeMidnightAfterAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		await SeedAsync(connection, factory, StrengthId, 101, new DateTime(2026, 12, 4, 23, 30, 0, DateTimeKind.Unspecified));
		await SeedAsync(connection, factory, StrengthId, 102, new DateTime(2026, 12, 5, 0, 0, 0, DateTimeKind.Unspecified));
		await SeedAsync(connection, factory, StrengthId, 103, new DateTime(2026, 12, 3, 23, 59, 59, DateTimeKind.Unspecified));
		await SeedAsync(connection, factory, StrengthId, 104, new DateTime(2026, 12, 4, 0, 0, 0, DateTimeKind.Unspecified));

		// Act
		using var response = await PostAsync(client, """{"scope":"activities","from":"2026-12-04","to":"2026-12-04"}""");

		// Assert
		(await ReadAsync(response))["activityRows"]!.GetValue<int>().ShouldBe(2);
		(await ReadActivitiesAsync(connection)).Select(r => r.ActivityId).ShouldBe([101, 104]);
	}

	[Fact]
	public async Task ReprocessActivitiesShouldTouchOnlyTheRangeAndSurviveAMovedStartAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		await SeedProfileAsync(connection);
		await SeedAsync(connection, factory, RunId);
		await SeedAsync(connection, factory, StrengthId);
		using var full = await PostAsync(client, """{"scope":"activities"}""");
		var strengthBefore = (await ReadActivitiesAsync(connection)).Single(r => r.ActivityId == StrengthId);
		_time.Advance(TimeSpan.FromHours(1));

		// The run's start moves from its day to the day the range names, across the range's edge.
		var moved = new DateTime(2026, 12, 5, 7, 0, 0, DateTimeKind.Unspecified);
		await MoveStartAsync(connection, RunId, moved);

		// Act
		using var response = await PostAsync(client, """{"scope":"activities","from":"2026-12-05","to":"2026-12-05"}""");

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await ReadAsync(response))["activityRows"]!.GetValue<int>().ShouldBe(1);
		var rows = await ReadActivitiesAsync(connection);
		rows.Select(r => r.ActivityId).ShouldBe([RunId, StrengthId]);
		rows[0].Date.ShouldBe(new DateOnly(2026, 12, 5));
		rows[0].ProjectedAt.ShouldBe(_time.GetUtcNow());
		rows[1].ProjectedAt.ShouldBe(strengthBefore.ProjectedAt);
		(await ReadSetsAsync(connection)).ShouldNotBeEmpty();
	}

	[Theory]
	[InlineData("LOCK TABLE activities IN SHARE ROW EXCLUSIVE MODE")]
	[InlineData("LOCK TABLE strength_sets IN SHARE ROW EXCLUSIVE MODE")]
	public async Task ReprocessActivitiesShouldTakeTheTableLocksBeforeReadingTheRawRowsAsync(string lockSql)
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		await SeedAsync(connection, factory, StrengthId);
		var token = TestContext.Current.CancellationToken;
		await using var holder = new NpgsqlConnection(connection);
		await holder.OpenAsync(token);
		await using var transaction = await holder.BeginTransactionAsync(token);
#pragma warning disable CA2100 // The statement is one of the two literal inline data values.
		await using (var lockCommand = new NpgsqlCommand(lockSql, holder, transaction))
		{
			await lockCommand.ExecuteNonQueryAsync(token);
		}
#pragma warning restore CA2100

		// Act: a second activity lands while the lock is held; a run that took the locks first reads it, one that read before waiting would miss it.
#pragma warning disable CA2025 // The run is awaited in the finally block below, before the client is disposed.
		var run = PostAsync(client, """{"scope":"activities"}""");
#pragma warning restore CA2025
		HttpResponseMessage response;
		try
		{
			await Task.Delay(TimeSpan.FromSeconds(1), token);
			await SeedAsync(connection, factory, RunId);
			await transaction.CommitAsync(token);
		}
		finally
		{
			response = await run;
		}

		using var disposable = response;

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await ReadAsync(response))["activityRows"]!.GetValue<int>().ShouldBe(2);
	}

	[Theory]
	[InlineData("missing-blob")]
	[InlineData("sha-mismatch")]
	[InlineData("corrupt-zip")]
	public async Task ReprocessActivitiesShouldFailNamingTheActivityAndChangeNothingAsync(string fault)
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		await SeedProfileAsync(connection);
		await SeedAsync(connection, factory, StrengthId);
		using var first = await PostAsync(client, """{"scope":"activities"}""");
		var before = await HashRowsAsync(connection);
		await BreakAsync(connection, factory, fault);
		_time.Advance(TimeSpan.FromHours(1));

		// Act
		using var response = await PostAsync(client, """{"scope":"activities"}""");

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
		response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
		var problem = await ReadAsync(response);
		problem["type"]!.GetValue<string>().ShouldBe("urn:autonomics:problem:reprocess-integrity");
		problem["detail"]!.GetValue<string>().ShouldBe(fault switch
		{
			"missing-blob" => "Activity 90000000011 has no stored FIT file.",
			"sha-mismatch" => "The stored FIT file of activity 90000000011 does not match the hash of its raw row.",
			_ => "The stored FIT file of activity 90000000011 cannot be decoded.",
		});
		(await HashRowsAsync(connection)).ShouldBe(before);
	}

	[Fact]
	public async Task ActivityDetailShouldServeTheStrengthSampleWithZonesAndSetsAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		await SeedProfileAsync(connection);
		await SeedAsync(connection, factory, RunId);
		await SeedAsync(connection, factory, StrengthId);
		using var reprocessed = await PostAsync(client, """{"scope":"activities"}""");
		reprocessed.StatusCode.ShouldBe(HttpStatusCode.OK);

		// Act
		using var response = await client.GetAsync(new Uri($"/autonomics/api/activities/{StrengthId}", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var detail = await ReadAsync(response);
		detail["activity"]!["activityId"]!.GetValue<long>().ShouldBe(StrengthId);
		detail["activity"]!["kind"]!.GetValue<string>().ShouldBe("strength");
		var exercises = detail["strengthExercises"]!.AsArray();
		exercises.Select(e => e!["exercise"]!.GetValue<string>()).ShouldBe(["Leg Press", "Weighted Leg Curl", "Weighted Leg Extensions"]);
		exercises.SelectMany(e => e!["sets"]!.AsArray().Select(s => s!["reps"]!.GetValue<int>())).ShouldBe([12, 12, 12, 20, 20, 20, 20, 20, 20]);
		exercises.SelectMany(e => e!["sets"]!.AsArray().Select(s => s!["weightKg"]!.GetValue<decimal>())).ShouldBe([267m, 267m, 267m, 36.5m, 36.5m, 36.5m, 36.5m, 36.5m, 36.5m]);
		exercises.SelectMany(e => e!["sets"]!.AsArray().Select(s => s!["topSet"]!.GetValue<bool>())).ShouldBe([true, false, false, true, false, false, true, false, false]);
		detail["zones"]!.AsArray().Count.ShouldBe(5);
		detail["zoneProfile"]!["id"]!.GetValue<long>().ShouldBe(await ReadProfileIdAsync(connection));
		var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
		body.ShouldNotContain(ReadMeta(StrengthId).GetProperty("activityName").GetString()!);
	}

	[Fact]
	public async Task ActivityDetailShouldMatchTheListEntryOfTheStrengthSampleAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		await SeedProfileAsync(connection);
		await SeedAsync(connection, factory, StrengthId);
		using var reprocessed = await PostAsync(client, """{"scope":"activities"}""");
		reprocessed.StatusCode.ShouldBe(HttpStatusCode.OK);

		// Act
		using var list = await client.GetAsync(new Uri("/autonomics/api/activities?from=2026-12-01&to=2026-12-07", UriKind.Relative), TestContext.Current.CancellationToken);
		using var detail = await client.GetAsync(new Uri($"/autonomics/api/activities/{StrengthId}", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		list.StatusCode.ShouldBe(HttpStatusCode.OK);
		detail.StatusCode.ShouldBe(HttpStatusCode.OK);
		var entry = (await ReadAsync(list))["activities"]!.AsArray().Single(a => a!["activityId"]!.GetValue<long>() == StrengthId)!;
		(await ReadAsync(detail))["activity"]!.ToJsonString().ShouldBe(entry.ToJsonString());
	}

	[Fact]
	public async Task ActivityDetailShouldServeTheRunWithoutSetsAndRuleAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		await SeedProfileAsync(connection);
		await SeedAsync(connection, factory, RunId);
		using var reprocessed = await PostAsync(client, """{"scope":"activities"}""");
		reprocessed.StatusCode.ShouldBe(HttpStatusCode.OK);

		// Act
		using var response = await client.GetAsync(new Uri($"/autonomics/api/activities/{RunId}", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var detail = await ReadAsync(response);
		detail["activity"]!["kind"]!.GetValue<string>().ShouldBe("run");
		(detail["strengthExercises"] is null).ShouldBeTrue();
		(detail["workoutRule"] is null).ShouldBeTrue();
		detail["zones"]!.AsArray().Count.ShouldBe(5);
	}

	[Fact]
	public async Task ActivityDetailShouldServeTheMatchedRuleAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		await SeedProfileAsync(connection);
		await SeedAsync(connection, factory, RunId);
		using var first = await PostAsync(client, """{"scope":"activities"}""");
		var settings = await ReadAsync(await client.GetAsync(new Uri(SettingsPath, UriKind.Relative), TestContext.Current.CancellationToken));
		settings["runClassification"] = JsonNode.Parse("""{"rules":[{"name":"Everything","workoutType":"sprint"}]}""");

		// Act
		using var body = new StringContent(settings.ToJsonString(), Encoding.UTF8, "application/json");
		using var put = await client.PutAsync(new Uri(SettingsPath, UriKind.Relative), body, TestContext.Current.CancellationToken);
		using var reprocessed = await PostAsync(client, """{"scope":"activities"}""");
		using var response = await client.GetAsync(new Uri($"/autonomics/api/activities/{RunId}", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		put.StatusCode.ShouldBe(HttpStatusCode.OK);
		reprocessed.StatusCode.ShouldBe(HttpStatusCode.OK);
		var detail = await ReadAsync(response);
		detail["workoutRule"]!.GetValue<string>().ShouldBe("Everything");
		detail["activity"]!["workoutType"]!.GetValue<string>().ShouldBe("sprint");
	}

	[Fact]
	public async Task ActivityDetailShouldAnswerNotFoundForAnUnknownIdAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri("/autonomics/api/activities/123", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
		response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
		var problem = await ReadAsync(response);
		problem["title"]!.GetValue<string>().ShouldBe("No activity has id 123.");
	}

	[Fact]
	public async Task ActivityDetailShouldAnswerInternalServerErrorWhenTheStoredBlobDoesNotMatchAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		await SeedProfileAsync(connection);
		await SeedAsync(connection, factory, RunId);
		await SeedAsync(connection, factory, StrengthId);
		using var reprocessed = await PostAsync(client, """{"scope":"activities"}""");
		reprocessed.StatusCode.ShouldBe(HttpStatusCode.OK);
		await BreakStrengthBlobAsync(factory);

		// Act
		using var response = await client.GetAsync(new Uri($"/autonomics/api/activities/{StrengthId}", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
		response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
		var problem = await ReadAsync(response);
		problem["type"]!.GetValue<string>().ShouldBe("urn:autonomics:problem:reprocess-integrity");
		problem["title"]!.GetValue<string>().ShouldBe("The stored FIT file of activity 90000000011 cannot be read.");
	}

	[Fact]
	public async Task WorkoutTypeOverrideWrittenBeforeTheFirstReprocessShouldBeAppliedAsync()
	{
		// passes-at-base: the projection already reads the table; this pins that a row written the way db-seed writes it (no PUT, no API) is applied by the first reprocess.
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		await SeedProfileAsync(connection);
		await SeedAsync(connection, factory, RunId);
		await using (var source = new NpgsqlConnection(connection))
		{
			await source.OpenAsync(TestContext.Current.CancellationToken);
			await using var command = new NpgsqlCommand("INSERT INTO activity_workout_overrides (activity_id, workout_type, updated_at) VALUES (@id, 'threshold', @at)", source);
			command.Parameters.AddWithValue("id", RunId);
			command.Parameters.AddWithValue("at", new DateTimeOffset(2026, 3, 1, 8, 30, 0, TimeSpan.Zero));
			await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
		}

		// Act
		using var reprocessed = await PostAsync(client, """{"scope":"activities"}""");

		// Assert
		reprocessed.StatusCode.ShouldBe(HttpStatusCode.OK);
		var row = (await ReadActivitiesAsync(connection)).ShouldHaveSingleItem();
		row.WorkoutType.ShouldBe("threshold");
		row.WorkoutRule.ShouldBe("Manual override");
	}

	[Fact]
	public async Task WorkoutTypeOverrideShouldBeSavedReprocessedAndServedAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		await SeedProfileAsync(connection);
		await SeedAsync(connection, factory, RunId);
		using var reprocessed = await PostAsync(client, """{"scope":"activities"}""");
		reprocessed.StatusCode.ShouldBe(HttpStatusCode.OK);

		// Act
		using var response = await PutWorkoutTypeAsync(client, RunId, """{"workoutType":"threshold"}""");

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var detail = await ReadAsync(response);
		detail["activity"]!["workoutType"]!.GetValue<string>().ShouldBe("threshold");
		detail["workoutRule"]!.GetValue<string>().ShouldBe("Manual override");
		detail["workoutTypeOverridden"]!.GetValue<bool>().ShouldBeTrue();
		var row = (await ReadActivitiesAsync(connection)).ShouldHaveSingleItem();
		row.WorkoutType.ShouldBe("threshold");
		row.WorkoutRule.ShouldBe("Manual override");
		(await CountOverridesAsync(connection)).ShouldBe(1L);
	}

	[Fact]
	public async Task WorkoutTypeOverrideResetShouldClearTheOverrideAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		await SeedProfileAsync(connection);
		await SeedAsync(connection, factory, RunId);
		using var reprocessed = await PostAsync(client, """{"scope":"activities"}""");
		reprocessed.StatusCode.ShouldBe(HttpStatusCode.OK);
		using var saved = await PutWorkoutTypeAsync(client, RunId, """{"workoutType":"threshold"}""");
		saved.StatusCode.ShouldBe(HttpStatusCode.OK);

		// Act
		using var reset = await PutWorkoutTypeAsync(client, RunId, """{"workoutType":null}""");

		// Assert
		reset.StatusCode.ShouldBe(HttpStatusCode.OK);
		var detail = await ReadAsync(reset);
		detail["activity"]!["workoutType"]!.GetValue<string>().ShouldBe("other");
		(detail["workoutRule"] is null).ShouldBeTrue();
		detail["workoutTypeOverridden"]!.GetValue<bool>().ShouldBeFalse();
		var row = (await ReadActivitiesAsync(connection)).ShouldHaveSingleItem();
		row.WorkoutType.ShouldBe("other");
		row.WorkoutRule.ShouldBeNull();
		(await CountOverridesAsync(connection)).ShouldBe(0L);
	}

	[Fact]
	public async Task WorkoutTypeOverrideShouldSurviveReprocessAndRuleEditsAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		await SeedProfileAsync(connection);
		await SeedAsync(connection, factory, RunId);
		using var reprocessed = await PostAsync(client, """{"scope":"activities"}""");
		reprocessed.StatusCode.ShouldBe(HttpStatusCode.OK);
		using var saved = await PutWorkoutTypeAsync(client, RunId, """{"workoutType":"threshold"}""");
		saved.StatusCode.ShouldBe(HttpStatusCode.OK);

		// Act: a full reprocess, then a rule edit that reprocesses every activity.
		using var second = await PostAsync(client, """{"scope":"activities"}""");
		var afterReprocess = (await ReadActivitiesAsync(connection)).ShouldHaveSingleItem();
		var settings = await ReadAsync(await client.GetAsync(new Uri(SettingsPath, UriKind.Relative), TestContext.Current.CancellationToken));
		settings["runClassification"] = JsonNode.Parse("""{"rules":[{"name":"Everything","workoutType":"sprint"}]}""");
		using var body = new StringContent(settings.ToJsonString(), Encoding.UTF8, "application/json");
		using var put = await client.PutAsync(new Uri(SettingsPath, UriKind.Relative), body, TestContext.Current.CancellationToken);

		// Assert
		second.StatusCode.ShouldBe(HttpStatusCode.OK);
		put.StatusCode.ShouldBe(HttpStatusCode.OK);
		afterReprocess.WorkoutType.ShouldBe("threshold");
		afterReprocess.WorkoutRule.ShouldBe("Manual override");
		var afterRuleEdit = (await ReadActivitiesAsync(connection)).ShouldHaveSingleItem();
		afterRuleEdit.WorkoutType.ShouldBe("threshold");
		afterRuleEdit.WorkoutRule.ShouldBe("Manual override");
		(await CountOverridesAsync(connection)).ShouldBe(1L);
	}

	[Fact]
	public async Task WorkoutTypeOverrideShouldReprocessTheRunsOwnLocalDayAsync()
	{
		// Arrange: a run that starts late on its local day, near the edge of the one-day range the override reprocesses.
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		await SeedProfileAsync(connection);
		await SeedAsync(connection, factory, RunId, 101, new DateTime(2026, 12, 4, 23, 40, 0, DateTimeKind.Unspecified));
		using var reprocessed = await PostAsync(client, """{"scope":"activities"}""");
		reprocessed.StatusCode.ShouldBe(HttpStatusCode.OK);
		var before = (await ReadActivitiesAsync(connection)).ShouldHaveSingleItem();
		_time.Advance(TimeSpan.FromHours(1));

		// Act
		using var response = await PutWorkoutTypeAsync(client, 101, """{"workoutType":"threshold"}""");

		// Assert: the one-day reprocess picked the run by its local date, so the row was rebuilt with the override.
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var row = (await ReadActivitiesAsync(connection)).ShouldHaveSingleItem();
		row.WorkoutType.ShouldBe("threshold");
		row.WorkoutRule.ShouldBe("Manual override");
		row.ProjectedAt.ShouldBe(_time.GetUtcNow());
		row.ProjectedAt.ShouldNotBe(before.ProjectedAt);
	}

	[Fact]
	public async Task WorkoutTypeOverrideShouldAnswerNotFoundForAnUnknownIdAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);

		// Act
		using var response = await PutWorkoutTypeAsync(client, 123, """{"workoutType":"threshold"}""");

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
		response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
	}

	[Fact]
	public async Task WorkoutTypeOverrideShouldAnswerBadRequestForANonRunAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		await SeedProfileAsync(connection);
		await SeedAsync(connection, factory, StrengthId);
		using var reprocessed = await PostAsync(client, """{"scope":"activities"}""");
		reprocessed.StatusCode.ShouldBe(HttpStatusCode.OK);

		// Act
		using var response = await PutWorkoutTypeAsync(client, StrengthId, """{"workoutType":"threshold"}""");

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
		var problem = await ReadAsync(response);
		problem["errors"]!.AsObject().ContainsKey("workoutType").ShouldBeTrue();
		(await CountOverridesAsync(connection)).ShouldBe(0L);
	}

	[Theory]
	[InlineData("""{}""")]
	[InlineData("""{"workoutType":"long_z2"}""")]
	public async Task WorkoutTypeOverrideShouldAnswerBadRequestForAMissingOrUnknownTypeAsync(string body)
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		await SeedProfileAsync(connection);
		await SeedAsync(connection, factory, RunId);
		using var reprocessed = await PostAsync(client, """{"scope":"activities"}""");
		reprocessed.StatusCode.ShouldBe(HttpStatusCode.OK);

		// Act
		using var response = await PutWorkoutTypeAsync(client, RunId, body);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
		response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
		(await CountOverridesAsync(connection)).ShouldBe(0L);
	}

	[Fact]
	public async Task WorkoutTypeOverrideShouldKeepTheStoredWriteWhenTheReprocessAfterItFailsAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		await SeedProfileAsync(connection);
		await SeedAsync(connection, factory, RunId);
		using var reprocessed = await PostAsync(client, """{"scope":"activities"}""");
		reprocessed.StatusCode.ShouldBe(HttpStatusCode.OK);
		await BreakAsync(connection, factory, "corrupt-zip");

		// Act
		using var response = await PutWorkoutTypeAsync(client, RunId, """{"workoutType":"threshold"}""");

		// Assert: the one-day reprocess fails on the corrupt zip, so the stored write stays and the answer is the integrity 500.
		response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
		var problem = await ReadAsync(response);
		problem["type"]!.GetValue<string>().ShouldBe("urn:autonomics:problem:reprocess-integrity");
		problem["title"]!.GetValue<string>().ShouldBe("Override saved; the reprocess failed.");
		(await CountOverridesAsync(connection)).ShouldBe(1L);
		var row = (await ReadActivitiesAsync(connection)).ShouldHaveSingleItem();
		row.WorkoutType.ShouldBe("other");
		row.WorkoutRule.ShouldBeNull();
	}

	[Fact]
	public async Task WorkoutTypeOverrideShouldReplaceAnEarlierOverrideAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		await SeedProfileAsync(connection);
		await SeedAsync(connection, factory, RunId);
		using var reprocessed = await PostAsync(client, """{"scope":"activities"}""");
		reprocessed.StatusCode.ShouldBe(HttpStatusCode.OK);
		using var first = await PutWorkoutTypeAsync(client, RunId, """{"workoutType":"threshold"}""");
		first.StatusCode.ShouldBe(HttpStatusCode.OK);

		// Act
		using var second = await PutWorkoutTypeAsync(client, RunId, """{"workoutType":"intervals"}""");

		// Assert: one row per activity, replaced in place.
		second.StatusCode.ShouldBe(HttpStatusCode.OK);
		var detail = await ReadAsync(second);
		detail["activity"]!["workoutType"]!.GetValue<string>().ShouldBe("intervals");
		detail["workoutRule"]!.GetValue<string>().ShouldBe("Manual override");
		detail["workoutTypeOverridden"]!.GetValue<bool>().ShouldBeTrue();
		(await CountOverridesAsync(connection)).ShouldBe(1L);
	}

	[Fact]
	public async Task WorkoutTypeOverridesShouldRefuseAWorkoutTypeThatIsNotAWireNameAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		await SeedAsync(connection, factory, RunId);
		using var reprocessed = await PostAsync(client, """{"scope":"activities"}""");
		await using var source = new NpgsqlConnection(connection);
		await source.OpenAsync(TestContext.Current.CancellationToken);
		await using var command = new NpgsqlCommand("INSERT INTO activity_workout_overrides (activity_id, workout_type, updated_at) VALUES (@id, 'long_z2', now())", source);
		command.Parameters.AddWithValue("id", RunId);

		// Act
		var failure = await Should.ThrowAsync<PostgresException>(() => command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken));

		// Assert
		reprocessed.StatusCode.ShouldBe(HttpStatusCode.OK);
		failure.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
	}

	private static async Task BreakStrengthBlobAsync(AutonomicsWebApplicationFactory factory)
	{
		var token = TestContext.Current.CancellationToken;
		await using var blobs = await factory.Services.GetRequiredService<IDbContextFactory<BlobDbContext>>().CreateDbContextAsync(token);
		var blob = await blobs.ActivityFitBlobs.SingleAsync(b => b.ActivityId == StrengthId, token);
		blob.Sha256 = new string('0', 64);
		await blobs.SaveChangesAsync(token);
	}

	private static string SamplePath(string name) => Path.Combine(AppContext.BaseDirectory, "Samples", name);

	private static byte[] ReadZip(long id) => File.ReadAllBytes(SamplePath($"{id}.zip"));

	private static string ReadMetaText(long id) => File.ReadAllText(SamplePath($"{id}_meta.json"));

	private static JsonElement ReadMeta(long id) => JsonElement.Parse(ReadMetaText(id));

	// What the FIT says, read with the extractor under test's own source of truth (M1.5), never assumed.
	private static string ExpectedHrSource(long id) => FitScalarExtractor.Extract(ReadZip(id), null, 162, 390)!.HrSource.ToString().ToUpperInvariant() switch
	{
		"STRAP" => "strap",
		"OPTICAL" => "optical",
		_ => "unknown",
	};

	private static string ExerciseName(string? key) => string.Join(' ', (key ?? "UNKNOWN").Split('_').Select(w => char.ToUpperInvariant(w[0]) + CultureInfo.InvariantCulture.TextInfo.ToLower(w[1..])));

	private static decimal? Kilograms(JsonElement entry, string name) => entry.TryGetProperty(name, out var grams) && grams.GetDecimal() > 0 ? grams.GetDecimal() / 1000m : null;

	private static decimal Number(JsonElement meta, string name) => meta.GetProperty(name).GetDecimal();

	// The profile SeedProfileAsync stores, as the extractor takes it.
	private static HrZoneProfileDto SeededProfile(long id) => new()
	{
		Id = id,
		ValidFrom = new DateOnly(2026, 1, 1),
		Method = HrZoneMethod.PercentMax,
		MaxHrBpm = 190,
		RestingHrBpm = 50,
		Z1Floor = 95,
		Z2Floor = 114,
		Z3Floor = 133,
		Z4Floor = 152,
		Z5Floor = 171,
	};

	private static string WithoutSplits(string meta)
	{
		var node = JsonNode.Parse(meta)!.AsObject();
		node.Remove("fastestSplit_1000").ShouldBeTrue();
		node.Remove("fastestSplit_5000").ShouldBeTrue();
		return node.ToJsonString();
	}

	private static async Task<long> ReadProfileIdAsync(string connection)
	{
		await using var source = new NpgsqlConnection(connection);
		await source.OpenAsync(TestContext.Current.CancellationToken);
		await using var command = new NpgsqlCommand("SELECT id FROM hr_zone_profiles", source);
		return (long)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
	}

	private static string Sha(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

	private static HttpClient CreateClient(AutonomicsWebApplicationFactory factory) =>
		factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

	private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string body)
	{
		using var content = new StringContent(body, Encoding.UTF8, "application/json");
		return await client.PostAsync(new Uri(ReprocessPath, UriKind.Relative), content, TestContext.Current.CancellationToken);
	}

	private static async Task<HttpResponseMessage> PutWorkoutTypeAsync(HttpClient client, long activityId, string body)
	{
		using var content = new StringContent(body, Encoding.UTF8, "application/json");
		return await client.PutAsync(new Uri($"/autonomics/api/activities/{activityId}/workout-type", UriKind.Relative), content, TestContext.Current.CancellationToken);
	}

	private static async Task<long> CountOverridesAsync(string connection)
	{
		await using var source = new NpgsqlConnection(connection);
		await source.OpenAsync(TestContext.Current.CancellationToken);
		await using var command = new NpgsqlCommand("SELECT count(*) FROM activity_workout_overrides", source);
		return (long)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
	}

	private static async Task<JsonObject> ReadAsync(HttpResponseMessage response) =>
		(await response.Content.ReadFromJsonAsync<JsonObject>(TestContext.Current.CancellationToken))!;

	// The zips are the committed samples: the raw row and the blob are stored as the seeder would store them.
	private static Task SeedAsync(string connection, AutonomicsWebApplicationFactory factory, long id) =>
		SeedAsync(connection, factory, id, id, DateTime.Parse(ReadMeta(id).GetProperty("startTimeLocal").GetString()!, CultureInfo.InvariantCulture));

	// Stores the sample `source` under another id and start time, to probe the range edges.
	private static async Task SeedAsync(string connection, AutonomicsWebApplicationFactory factory, long source, long id, DateTime start, bool withoutSplits = false)
	{
		var token = TestContext.Current.CancellationToken;
		var zip = ReadZip(source);
		var meta = withoutSplits ? WithoutSplits(ReadMetaText(source)) : ReadMetaText(source);
		await using var database = new NpgsqlConnection(connection);
		await database.OpenAsync(token);
		await using var command = new NpgsqlCommand(
			"INSERT INTO garmin_activity_raw (activity_id, meta, fit_sha256, start_time_local, fetched_at, source) VALUES (@id, @meta::jsonb, @sha, @start, @fetched, 'archive')",
			database);
		command.Parameters.AddWithValue("id", id);
		command.Parameters.AddWithValue("meta", meta);
		command.Parameters.AddWithValue("sha", Sha(zip));
		command.Parameters.AddWithValue("start", start);
		command.Parameters.AddWithValue("fetched", new DateTimeOffset(2026, 12, 9, 9, 0, 0, TimeSpan.Zero));
		await command.ExecuteNonQueryAsync(token);
		await StoreBlobAsync(factory, id, Sha(zip), zip);
	}

	private static async Task StoreBlobAsync(AutonomicsWebApplicationFactory factory, long id, string sha, byte[] zip)
	{
		var token = TestContext.Current.CancellationToken;
		await using var blobs = await factory.Services.GetRequiredService<IDbContextFactory<BlobDbContext>>().CreateDbContextAsync(token);
		blobs.ActivityFitBlobs.Add(new ActivityFitBlobEntity { ActivityId = id, Sha256 = sha, ZipBytes = zip, CreatedAt = new DateTimeOffset(2026, 12, 9, 9, 0, 0, TimeSpan.Zero) });
		await blobs.SaveChangesAsync(token);
	}

	private static async Task BreakAsync(string connection, AutonomicsWebApplicationFactory factory, string fault)
	{
		var token = TestContext.Current.CancellationToken;
		await using var blobs = await factory.Services.GetRequiredService<IDbContextFactory<BlobDbContext>>().CreateDbContextAsync(token);
		var blob = await blobs.ActivityFitBlobs.SingleAsync(token);
		switch (fault)
		{
			case "missing-blob":
				blobs.ActivityFitBlobs.Remove(blob);
				break;
			case "sha-mismatch":
				blob.Sha256 = new string('0', 64);
				break;
			default:
				blob.ZipBytes = Encoding.UTF8.GetBytes("not a zip");
				blob.Sha256 = Sha(blob.ZipBytes);
				await SetRawShaAsync(connection, blob.Sha256);
				break;
		}

		await blobs.SaveChangesAsync(token);
	}

	private static async Task SetRawShaAsync(string connection, string sha)
	{
		await using var source = new NpgsqlConnection(connection);
		await source.OpenAsync(TestContext.Current.CancellationToken);
		await using var command = new NpgsqlCommand("UPDATE garmin_activity_raw SET fit_sha256 = @sha", source);
		command.Parameters.AddWithValue("sha", sha);
		await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
	}

	private static async Task MoveStartAsync(string connection, long id, DateTime start)
	{
		await using var source = new NpgsqlConnection(connection);
		await source.OpenAsync(TestContext.Current.CancellationToken);
		await using var command = new NpgsqlCommand("UPDATE garmin_activity_raw SET start_time_local = @start WHERE activity_id = @id", source);
		command.Parameters.AddWithValue("start", start);
		command.Parameters.AddWithValue("id", id);
		await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
	}

	// A percent-of-maximum profile for 190 bpm, valid before every sample.
	private static async Task SeedProfileAsync(string connection, string validFrom = "2026-01-01")
	{
		await using var source = new NpgsqlConnection(connection);
		await source.OpenAsync(TestContext.Current.CancellationToken);
		await using var command = new NpgsqlCommand(
			"INSERT INTO hr_zone_profiles (valid_from, max_hr_bpm, resting_hr_bpm, z1_floor, z2_floor, z3_floor, z4_floor, z5_floor, method) VALUES (@from, 190, 50, 95, 114, 133, 152, 171, 'percent_max')",
			source);
		command.Parameters.AddWithValue("from", DateOnly.Parse(validFrom, CultureInfo.InvariantCulture));
		await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
	}

	private static async Task<string> HashRowsAsync(string connection)
	{
		await using var source = new NpgsqlConnection(connection);
		await source.OpenAsync(TestContext.Current.CancellationToken);
		await using var command = new NpgsqlCommand(
			"SELECT md5(coalesce((SELECT string_agg((to_jsonb(a) - 'projected_at')::text, ',' ORDER BY activity_id) FROM activities a), '') || '|' || coalesce((SELECT string_agg((to_jsonb(s) - 'projected_at')::text, ',' ORDER BY activity_id, ordinal) FROM strength_sets s), ''))",
			source);
		return (string)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
	}

	private static async Task<List<ActivityRow>> ReadActivitiesAsync(string connection)
	{
		var token = TestContext.Current.CancellationToken;
		await using var source = new NpgsqlConnection(connection);
		await source.OpenAsync(token);
		await using var command = new NpgsqlCommand(
			"SELECT activity_id, start_time_local, date, type_key, name, distance_m, duration_s, moving_s, elevation_gain_m, avg_speed_mps, training_load, aerobic_te, anaerobic_te, avg_respiration, "
			+ "avg_hr_bpm, max_hr_bpm, avg_power_w, w_per_bpm, fastest_1k_s, hr_source, zone_profile_id, z1_s, z2_s, z3_s, z4_s, z5_s, fit_sha256, fit_version, projector_version, projected_at, decoupling_percent, fastest_5k_s, workout_type, workout_rule "
			+ "FROM activities ORDER BY activity_id",
			source);
		await using var reader = await command.ExecuteReaderAsync(token);
		var rows = new List<ActivityRow>();
		while (await reader.ReadAsync(token))
		{
			rows.Add(new ActivityRow(
				await reader.GetFieldValueAsync<long>(0, token),
				await reader.GetFieldValueAsync<DateTime>(1, token),
				await reader.GetFieldValueAsync<DateOnly>(2, token),
				await TextAsync(reader, 3, token),
				await TextAsync(reader, 4, token),
				await reader.GetFieldValueAsync<decimal?>(5, token),
				await reader.GetFieldValueAsync<decimal?>(6, token),
				await reader.GetFieldValueAsync<decimal?>(7, token),
				await reader.GetFieldValueAsync<decimal?>(8, token),
				await reader.GetFieldValueAsync<decimal?>(9, token),
				await reader.GetFieldValueAsync<decimal?>(10, token),
				await reader.GetFieldValueAsync<decimal?>(11, token),
				await reader.GetFieldValueAsync<decimal?>(12, token),
				await reader.GetFieldValueAsync<decimal?>(13, token),
				await reader.GetFieldValueAsync<int?>(14, token),
				await reader.GetFieldValueAsync<int?>(15, token),
				await reader.GetFieldValueAsync<int?>(16, token),
				await reader.GetFieldValueAsync<decimal?>(17, token),
				await reader.GetFieldValueAsync<decimal?>(18, token),
				await reader.GetFieldValueAsync<string>(19, token),
				await reader.GetFieldValueAsync<long?>(20, token),
				[
					await reader.GetFieldValueAsync<int?>(21, token),
					await reader.GetFieldValueAsync<int?>(22, token),
					await reader.GetFieldValueAsync<int?>(23, token),
					await reader.GetFieldValueAsync<int?>(24, token),
					await reader.GetFieldValueAsync<int?>(25, token),
				],
				await TextAsync(reader, 26, token),
				await reader.GetFieldValueAsync<int?>(27, token),
				await reader.GetFieldValueAsync<int>(28, token),
				await reader.GetFieldValueAsync<DateTimeOffset>(29, token),
				await reader.GetFieldValueAsync<decimal?>(30, token),
				await reader.GetFieldValueAsync<decimal?>(31, token),
				await TextAsync(reader, 32, token),
				await TextAsync(reader, 33, token)));
		}

		return rows;
	}

	private static async Task<List<SetRow>> ReadSetsAsync(string connection)
	{
		var token = TestContext.Current.CancellationToken;
		await using var source = new NpgsqlConnection(connection);
		await source.OpenAsync(token);
		await using var command = new NpgsqlCommand(
			"SELECT activity_id, ordinal, category, sub_category, exercise, sets, reps, max_weight_kg, volume_kg, projector_version, projected_at FROM strength_sets ORDER BY activity_id, ordinal",
			source);
		await using var reader = await command.ExecuteReaderAsync(token);
		var rows = new List<SetRow>();
		while (await reader.ReadAsync(token))
		{
			rows.Add(new SetRow(
				await reader.GetFieldValueAsync<long>(0, token),
				await reader.GetFieldValueAsync<int>(1, token),
				await TextAsync(reader, 2, token),
				await TextAsync(reader, 3, token),
				await reader.GetFieldValueAsync<string>(4, token),
				await reader.GetFieldValueAsync<int?>(5, token),
				await reader.GetFieldValueAsync<int?>(6, token),
				await reader.GetFieldValueAsync<decimal?>(7, token),
				await reader.GetFieldValueAsync<decimal?>(8, token),
				await reader.GetFieldValueAsync<int>(9, token),
				await reader.GetFieldValueAsync<DateTimeOffset>(10, token)));
		}

		return rows;
	}

	private static async Task<string?> TextAsync(NpgsqlDataReader reader, int ordinal, CancellationToken token) =>
		await reader.IsDBNullAsync(ordinal, token) ? null : await reader.GetFieldValueAsync<string>(ordinal, token);

	private sealed record ActivityRow(
		long ActivityId,
		DateTime StartTimeLocal,
		DateOnly Date,
		string? TypeKey,
		string? Name,
		decimal? DistanceM,
		decimal? DurationS,
		decimal? MovingS,
		decimal? ElevationGainM,
		decimal? AvgSpeedMps,
		decimal? TrainingLoad,
		decimal? AerobicTe,
		decimal? AnaerobicTe,
		decimal? AvgRespiration,
		int? AvgHrBpm,
		int? MaxHrBpm,
		int? AvgPowerW,
		decimal? WPerBpm,
		decimal? Fastest1kS,
		string HrSource,
		long? ZoneProfileId,
		int?[] Zones,
		string? FitSha256,
		int? FitVersion,
		int ProjectorVersion,
		DateTimeOffset ProjectedAt,
		decimal? DecouplingPercent,
		decimal? Fastest5kS,
		string? WorkoutType,
		string? WorkoutRule);

	private sealed record SetRow(
		long ActivityId,
		int Ordinal,
		string? Category,
		string? SubCategory,
		string Exercise,
		int? Sets,
		int? Reps,
		decimal? MaxWeightKg,
		decimal? VolumeKg,
		int ProjectorVersion,
		DateTimeOffset ProjectedAt);
}
