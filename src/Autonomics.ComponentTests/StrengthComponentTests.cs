using System.Net;
using System.Text.Json.Nodes;

using Autonomics.Storage;
using Autonomics.Storage.Entities;
using Autonomics.Testing;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

public sealed class StrengthComponentTests(PostgresFixture postgres)
{
	private const string Path = "/autonomics/api/strength";

	private static readonly DateOnly Monday = new(2026, 12, 7);

	[Fact]
	public async Task GetStrengthShouldGroupByRoutineInclusiveOfBothEndsAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var a1 = Session(Monday, "Full Body A", 3600m, 3000m);
		var b = Session(Monday.AddDays(2), "Full Body B", 3000m, 2500m);
		var a2 = Session(Monday.AddDays(4), "Full Body A", 3000m, 2500m);
		var run = RollupSeed.Activity(Monday.AddDays(1), "running", "threshold");
		var before = Session(Monday.AddDays(-1), "Full Body A", 1m, 1m);
		var after = Session(Monday.AddDays(5), "Full Body A", 1m, 1m);
		await RollupSeed.AddActivitiesAsync(factory, a2, b, run, before, a1, after);
		await RollupSeed.AddStrengthSetsAsync(
			factory,
			RollupSeed.StrengthSet(a1, 0, "Squat", 20m, 600m, sets: 3, reps: 30),
			RollupSeed.StrengthSet(a1, 1, "Pull Up", null, null, sets: 2, reps: 10),
			RollupSeed.StrengthSet(a1, 2, "Unknown", 5m, 50m, sets: 1, reps: 5, category: "UNKNOWN"),
			RollupSeed.StrengthSet(a2, 0, "Squat", 25m, 750m, sets: 3, reps: 30),
			RollupSeed.StrengthSet(b, 0, "Deadlift", 60m, 1200m, sets: 4, reps: 20),
			RollupSeed.StrengthSet(before, 0, "Squat", 99m, 999m),
			RollupSeed.StrengthSet(after, 0, "Squat", 99m, 999m));

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?from=2026-12-07&to=2026-12-11", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
		(json["from"]!.GetValue<string>(), json["to"]!.GetValue<string>(), json["sessions"]!.GetValue<int>(), json["spanDays"]!.GetValue<int>()).ShouldBe(("2026-12-07", "2026-12-11", 3, 5));
		json["sessionsPerWeek"]!.GetValue<decimal>().ShouldBe(4.2m);
		json["totalTonnageKg"]!.GetValue<decimal>().ShouldBe(2600m);
		json["setsPerWeek"]!.GetValue<decimal>().ShouldBe(18.2m);
		json["workMinutesPerWeek"]!.GetValue<decimal>().ShouldBe(186.7m);
		var routines = json["routines"]!.AsArray();
		routines.Select(r => r!["routine"]!.GetValue<string>()).ShouldBe(["Full Body A", "Full Body B"]);
		var sessions = routines[0]!["sessions"]!.AsArray();
		sessions.Select(s => s!["date"]!.GetValue<string>()).ShouldBe(["2026-12-07", "2026-12-11"]);
		sessions[0]!["sets"]!.GetValue<int>().ShouldBe(6);
		sessions[0]!["reps"]!.GetValue<int>().ShouldBe(45);
		sessions[0]!["tonnageKg"]!.GetValue<decimal>().ShouldBe(650m);
		sessions[0]!["durationS"]!.GetValue<decimal>().ShouldBe(3600m);
		sessions[0]!["movingS"]!.GetValue<decimal>().ShouldBe(3000m);
		var exercises = routines[0]!["exercises"]!.AsArray();
		exercises.Select(e => e!["exercise"]!.GetValue<string>()).ShouldBe(["Pull Up", "Squat"]);
		var squat = exercises[1]!;
		squat["cells"]!.AsArray().Select(c => c!["maxWeightKg"]!.GetValue<decimal>()).ShouldBe([20m, 25m]);
		squat["cells"]!.AsArray().Select(c => (c!["sets"]!.GetValue<int>(), c["reps"]!.GetValue<int>())).ShouldBe([(3, 30), (3, 30)]);
		squat["deltaKg"]!.GetValue<decimal>().ShouldBe(5m);
		var pullUp = exercises[0]!["cells"]!.AsArray();
		pullUp[0]!["performed"]!.GetValue<bool>().ShouldBeTrue();
		pullUp[0]!["maxWeightKg"].ShouldBeNull();
		pullUp[1]!["performed"]!.GetValue<bool>().ShouldBeFalse();
	}

	[Fact]
	public async Task GetStrengthShouldAnswerNoRoutinesForARangeWithoutSessionsAsync()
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
		json["sessions"]!.GetValue<int>().ShouldBe(0);
		json["sessionsPerWeek"].ShouldBeNull();
		json["totalTonnageKg"].ShouldBeNull();
		json["routines"]!.AsArray().ShouldBeEmpty();
	}

	[Theory]
	[InlineData("", "from")]
	[InlineData("?from=2026-12-07", "to")]
	[InlineData("?from=07.12.2026&to=2026-12-09", "from")]
	[InlineData("?from=2026-12-09&to=2026-12-07", "to")]
	[InlineData("?from=2000-01-01&to=2026-12-09", "to")]
	public async Task GetStrengthShouldRefuseAMissingBadOrReversedRangeAsync(string query, string field)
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
	public async Task GetStrengthWithoutADatabaseShouldAnswer503Async()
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
	public async Task GetStrengthShouldJudgeTheRangeAgainstTheStoredWeeklyTemplateAsync()
	{
		// Arrange: a stored plan of 2 sessions per week and 3 sessions in the 35-day range.
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var contexts = factory.Services.GetRequiredService<IDbContextFactory<AutonomicsDbContext>>();
		await using (var context = await contexts.CreateDbContextAsync(TestContext.Current.CancellationToken))
		{
			var row = await context.AppSettings.SingleOrDefaultAsync(TestContext.Current.CancellationToken);
			if (row is null)
			{
				context.AppSettings.Add(new AppSettingsEntity { Throttle = "{}", RunClassification = "{}", Targets = """{"plannedStrengthSessionsPerWeek":2}""", Strength = "{}" });
			}
			else
			{
				row.Targets = """{"plannedStrengthSessionsPerWeek":2}""";
			}

			await context.SaveChangesAsync(TestContext.Current.CancellationToken);
		}

		await RollupSeed.AddActivitiesAsync(
			factory,
			Session(Monday, "Full Body A", 3000m, 2500m),
			Session(Monday.AddDays(1), "Full Body A", 3000m, 2500m),
			Session(Monday.AddDays(2), "Full Body A", 3000m, 2500m));

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?from=2026-12-07&to=2027-01-10", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert: 3 of 10.0 planned over 5 weeks is 30.0%.
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
		(json["plannedSessionsPerWeek"]!.GetValue<int>(), json["plannedSessions"]!.GetValue<decimal>(), json["compliancePercent"]!.GetValue<decimal>()).ShouldBe((2, 10.0m, 30.0m));
	}

	private static ActivityEntity Session(DateOnly date, string name, decimal durationS, decimal movingS)
	{
		var activity = RollupSeed.Activity(date, "strength_training");
		activity.Name = name;
		activity.DurationS = durationS;
		activity.MovingS = movingS;
		return activity;
	}

	private static HttpClient CreateClient(AutonomicsWebApplicationFactory factory) =>
		factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
}
