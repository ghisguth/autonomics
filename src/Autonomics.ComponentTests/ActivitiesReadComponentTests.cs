using System.Net;
using System.Text.Json.Nodes;

using Autonomics.Testing;

using Microsoft.AspNetCore.Mvc.Testing;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

public sealed class ActivitiesReadComponentTests(PostgresFixture postgres)
{
	private const string Path = "/autonomics/api/activities";

	private static readonly DateOnly Monday = new(2026, 12, 7);

	[Fact]
	public async Task GetActivitiesShouldListEveryKindOldestFirstWithMissingValuesAsNullAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var hike = RollupSeed.Activity(Monday.AddDays(3), "hiking");
		hike.Name = "Invented Valley Hike";
		var run = RollupSeed.Activity(Monday, "running", "threshold");
		run.Name = "Invented Morning Run";
		run.DistanceM = 10004.6m;
		run.DurationS = 3000.4m;
		run.MovingS = 2990.5m;
		run.AvgSpeedMps = 3.3333m;
		run.ElevationGainM = 42.46m;
		run.AvgHrBpm = 160;
		run.MaxHrBpm = 175;
		run.AerobicTe = 3.84m;
		run.TrainingLoad = 120.25m;
		run.Fastest1kS = 289.96m;
		run.HrSource = "strap";
		run.Z1S = 90;
		run.Z4S = 1200;
		var strength = RollupSeed.Activity(Monday.AddDays(1), "strength_training");
		strength.Name = "Invented Strength Day";
		strength.DurationS = 3600m;
		var swim = RollupSeed.Activity(Monday.AddDays(2), "lap_swimming");
		swim.Name = "Invented Pool Swim";
		swim.DistanceM = 1500m;
		swim.AvgSpeedMps = 0.8m;
		var before = RollupSeed.Activity(Monday.AddDays(-1), "running", "other");
		var after = RollupSeed.Activity(Monday.AddDays(7), "hiking");
		await RollupSeed.AddActivitiesAsync(factory, hike, run, strength, swim, before, after);
		await RollupSeed.AddStrengthSetsAsync(
			factory,
			RollupSeed.StrengthSet(strength, 0, "Squat", 20m, 600m, sets: 3, reps: 30),
			RollupSeed.StrengthSet(strength, 1, "Pull Up", null, null, sets: 2, reps: 10),
			RollupSeed.StrengthSet(strength, 2, "Squat", 25.04m, 750m, sets: 1, reps: 5),
			RollupSeed.StrengthSet(strength, 3, "Unknown", 5m, 50m, sets: 1, reps: 5, category: "UNKNOWN"),
			RollupSeed.StrengthSet(before, 0, "Squat", 99m, 999m));

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?from=2026-12-07&to=2026-12-13", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
		body.ShouldNotContain("Invented");
		var json = JsonNode.Parse(body)!;
		(json["from"]!.GetValue<string>(), json["to"]!.GetValue<string>()).ShouldBe(("2026-12-07", "2026-12-13"));
		var activities = json["activities"]!.AsArray();
		activities.Select(a => a!["kind"]!.GetValue<string>()).ShouldBe(["run", "strength", "swim", "other"]);
		activities.Select(a => a!["typeKey"]!.GetValue<string>()).ShouldBe(["running", "strength_training", "lap_swimming", "hiking"]);

		var runJson = activities[0]!;
		runJson["workoutType"]!.GetValue<string>().ShouldBe("threshold");
		runJson["startTimeLocal"]!.GetValue<string>().ShouldBe("2026-12-07T07:30:00");
		runJson["distanceM"]!.GetValue<decimal>().ShouldBe(10005m);
		runJson["durationS"]!.GetValue<decimal>().ShouldBe(3000m);
		runJson["movingS"]!.GetValue<decimal>().ShouldBe(2991m);
		runJson["avgPaceSPerKm"]!.GetValue<decimal>().ShouldBe(300m);
		runJson["elevationGainM"]!.GetValue<decimal>().ShouldBe(42.5m);
		runJson["aerobicTe"]!.GetValue<decimal>().ShouldBe(3.8m);
		runJson["trainingLoad"]!.GetValue<decimal>().ShouldBe(120.3m);
		runJson["fastest1kS"]!.GetValue<decimal>().ShouldBe(290m);
		runJson["hrSource"]!.GetValue<string>().ShouldBe("strap");
		(runJson["z1Min"]!.GetValue<decimal>(), runJson["z4Min"]!.GetValue<decimal>()).ShouldBe((1.5m, 20m));
		runJson["z2Min"].ShouldBeNull();
		runJson["avgPowerW"].ShouldBeNull();
		runJson["sets"].ShouldBeNull();
		runJson["exercises"]!.AsArray().ShouldBeEmpty();

		var strengthJson = activities[1]!;
		strengthJson["workoutType"].ShouldBeNull();
		strengthJson["distanceM"].ShouldBeNull();
		strengthJson["avgPaceSPerKm"].ShouldBeNull();
		(strengthJson["sets"]!.GetValue<int>(), strengthJson["reps"]!.GetValue<int>()).ShouldBe((7, 50));
		strengthJson["tonnageKg"]!.GetValue<decimal>().ShouldBe(1400m);
		var exercises = strengthJson["exercises"]!.AsArray();
		exercises.Select(e => e!["exercise"]!.GetValue<string>()).ShouldBe(["Squat", "Pull Up"]);
		(exercises[0]!["sets"]!.GetValue<int>(), exercises[0]!["reps"]!.GetValue<int>(), exercises[0]!["maxWeightKg"]!.GetValue<decimal>()).ShouldBe((4, 35, 25m));
		exercises[1]!["maxWeightKg"].ShouldBeNull();

		var swimJson = activities[2]!;
		swimJson["distanceM"]!.GetValue<decimal>().ShouldBe(1500m);
		swimJson["avgPaceSPerKm"]!.GetValue<decimal>().ShouldBe(1250m);
		swimJson["tonnageKg"].ShouldBeNull();
		swimJson["exercises"]!.AsArray().ShouldBeEmpty();

		var hikeJson = activities[3]!;
		hikeJson["workoutType"].ShouldBeNull();
		hikeJson["distanceM"].ShouldBeNull();
		hikeJson["durationS"].ShouldBeNull();
		hikeJson["avgHrBpm"].ShouldBeNull();
		hikeJson["z1Min"].ShouldBeNull();
	}

	[Fact]
	public async Task GetActivitiesShouldAnswerAnEmptyListForARangeWithoutActivitiesAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?from=2026-12-07&to=2026-12-11", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
		json["from"]!.GetValue<string>().ShouldBe("2026-12-07");
		json["activities"]!.AsArray().ShouldBeEmpty();
	}

	[Theory]
	[InlineData("", "from")]
	[InlineData("?from=2026-12-07", "to")]
	[InlineData("?from=07.12.2026&to=2026-12-09", "from")]
	[InlineData("?from=2026-12-09&to=2026-12-07", "to")]
	[InlineData("?from=2000-01-01&to=2026-12-09", "to")]
	public async Task GetActivitiesShouldRefuseAMissingBadOrReversedRangeAsync(string query, string field)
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

	private static HttpClient CreateClient(AutonomicsWebApplicationFactory factory) =>
		factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
}
