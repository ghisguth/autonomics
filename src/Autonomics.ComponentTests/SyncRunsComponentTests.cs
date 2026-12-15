using System.Net;
using System.Text.Json.Nodes;

using Autonomics.Models;
using Autonomics.Storage;
using Autonomics.Testing;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

/// <summary><c>GET /api/sync/runs</c> over real Postgres (the shared fixture).</summary>
public sealed class SyncRunsComponentTests(PostgresFixture postgres)
{
	private static readonly DateOnly Window = new(2026, 12, 9);

	private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));

	[Theory]
	[InlineData("/autonomics/api/sync/runs")]
	[InlineData("/api/sync/runs")]
	public async Task LimitShouldReturnTheNewestRunsFirstWithEveryFieldAsync(string path)
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		var ids = await SeedAsync(factory);
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri(path + "?limit=2", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = await ReadAsync(response);
		json.Count.ShouldBe(2);
		json.Select(r => r!["id"]!.GetValue<long>()).ShouldBe([ids[2], ids[1]]);
		var newest = json[0]!.AsObject();
		newest["trigger"]!.GetValue<string>().ShouldBe("catchUp");
		newest["status"]!.GetValue<string>().ShouldBe("failed");
		newest["startedAt"]!.GetValue<DateTimeOffset>().ShouldBe(_time.GetUtcNow());
		newest["finishedAt"]!.GetValue<DateTimeOffset>().ShouldBe(_time.GetUtcNow());
		newest["dailyUpserts"]!.GetValue<int>().ShouldBe(0);
		newest["activitiesAdded"]!.GetValue<int>().ShouldBe(0);
		newest["error"]!.GetValue<string>().ShouldBe("ServerError at steps 2026-12-09");
		var middle = json[1]!.AsObject();
		middle["trigger"]!.GetValue<string>().ShouldBe("manual");
		middle["status"]!.GetValue<string>().ShouldBe("succeeded");
		middle["dailyUpserts"]!.GetValue<int>().ShouldBe(3);
		middle["activitiesAdded"]!.GetValue<int>().ShouldBe(1);
		middle["error"].ShouldBeNull();
	}

	[Fact]
	public async Task NoLimitShouldReturnEveryRunAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		var ids = await SeedAsync(factory);
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri("/api/sync/runs", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await ReadAsync(response)).Select(r => r!["id"]!.GetValue<long>()).ShouldBe([ids[2], ids[1], ids[0]]);
	}

	[Fact]
	public async Task LimitZeroShouldBeClampedToOneRunAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		var ids = await SeedAsync(factory);
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri("/api/sync/runs?limit=0", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await ReadAsync(response)).Select(r => r!["id"]!.GetValue<long>()).ShouldBe([ids[2]]);
	}

	[Fact]
	public async Task ANonNumericLimitShouldBeABadRequestAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri("/api/sync/runs?limit=abc", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
		response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
	}

	[Theory]
	[InlineData("/autonomics/api/sync/runs")]
	[InlineData("/api/sync/runs")]
	public async Task AnEmptyHistoryShouldBeAnEmptyArrayAsync(string path)
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await ReadAsync(response)).ShouldBeEmpty();
	}

	[Fact]
	public async Task EveryRunShouldCarryItsWindowFailedEndpointsAndCoolDownAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		var runs = factory.Services.GetRequiredService<ISyncRunStore>();
		var token = TestContext.Current.CancellationToken;
		var from = Window.AddDays(-6);
		const string counts = """{"requests":9,"profile":{"profile":{"stored":1,"empty":0,"noData":0,"failed":0}},"daily":{"heart_rate_variability":{"stored":0,"empty":0,"noData":0,"failed":3},"sleep":{"stored":3,"empty":0,"noData":0,"failed":0},"respiration":{"stored":2,"empty":0,"noData":0,"failed":1},"stats_and_body":{"stored":3,"empty":0,"noData":0,"failed":0}},"activities":{"listed":4,"added":1,"updated":0,"noFile":0,"failed":2}}""";
		var seeded = new List<(long Id, bool Picked)>();
		var partial = await FinishAsync(runs, from, new SyncRunFinish(SyncRunStatus.Partial, null, 8, 1, 3, counts, "3 failures; first: Transport at respiration 2026-12-08", Window.AddDays(-2)), seeded);
		var blocked = await FinishAsync(runs, from, new SyncRunFinish(SyncRunStatus.Failed, null, 0, 0, 1, "{}", "Blocked at stats_and_body 2026-12-11"), seeded);
		var rateLimited = await FinishAsync(runs, from, new SyncRunFinish(SyncRunStatus.Failed, null, 0, 0, 1, "{}", "RateLimited at sleep 2026-12-11"), seeded);
		var serverError = await FinishAsync(runs, from, new SyncRunFinish(SyncRunStatus.Failed, null, 0, 0, 1, "{\"daily\":[],\"activities\":\"x\"}", "ServerError at stats_and_body 2026-12-11"), seeded);
		var succeeded = await FinishAsync(runs, from, new SyncRunFinish(SyncRunStatus.Succeeded, null, 3, 0, 0, "{}", null), seeded);
		var partialStop = await FinishAsync(runs, from, new SyncRunFinish(SyncRunStatus.Partial, null, 1, 0, 1, "{}", "RateLimited at sleep 2026-12-11"), seeded);
		var otherSource = new SyncRunStore(factory.Services.GetRequiredService<IDbContextFactory<AutonomicsDbContext>>(), _time, Microsoft.Extensions.Options.Options.Create(new SyncSourceOptions { Source = "mock" }));
		var lastStop = await runs.GetLastStopAsync(token);
		var mock = await otherSource.StartRunAsync(SyncTrigger.Schedule, from, Window, "Connected", token);
		_time.Advance(TimeSpan.FromMinutes(1));
		await otherSource.FinishRunAsync(mock.Id, new SyncRunFinish(SyncRunStatus.Failed, null, 0, 0, 1, "{}", "RateLimited at sleep 2026-12-11"), token);
		(await runs.GetLastStopAsync(token)).ShouldBe(lastStop);
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri("/api/sync/runs", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = (await ReadAsync(response)).ToDictionary(r => r!["id"]!.GetValue<long>(), r => r!.AsObject());
		var partialJson = json[partial];
		partialJson["windowFrom"]!.GetValue<string>().ShouldBe("2026-12-03");
		partialJson["windowTo"]!.GetValue<string>().ShouldBe("2026-12-09");
		partialJson["resumeFrom"]!.GetValue<string>().ShouldBe("2026-12-07");
		partialJson["failures"]!.GetValue<int>().ShouldBe(3);
		partialJson["failedEndpoints"]!.AsArray().Select(e => $"{e!["section"]}/{e["name"]}/{e["failed"]}").ShouldBe(["daily/heart_rate_variability/3", "daily/respiration/1", "activities/activities/2"]);
		partialJson["coolDownUntil"].ShouldBeNull();
		json[blocked]["failedEndpoints"]!.AsArray().ShouldBeEmpty();
		foreach (var (id, picked) in seeded)
		{
			(json[id]["coolDownUntil"] is not null).ShouldBe(picked);
		}

		seeded.Select(s => s.Picked).ShouldBe([false, true, true, false, false, false]);
		json[blocked]["finishedAt"]!.GetValue<DateTimeOffset>().AddMinutes(30).ShouldBe(json[blocked]["coolDownUntil"]!.GetValue<DateTimeOffset>());
		json[rateLimited]["finishedAt"]!.GetValue<DateTimeOffset>().AddMinutes(30).ShouldBe(json[rateLimited]["coolDownUntil"]!.GetValue<DateTimeOffset>());
		json[serverError]["coolDownUntil"].ShouldBeNull();
		json[serverError]["failedEndpoints"]!.AsArray().ShouldBeEmpty();
		json[succeeded]["coolDownUntil"].ShouldBeNull();
		json[partialStop]["coolDownUntil"].ShouldBeNull();
		json[mock.Id]["status"]!.GetValue<string>().ShouldBe("failed");
		json[mock.Id]["coolDownUntil"].ShouldBeNull();
	}

	[Fact]
	public async Task EveryRunShouldCarryItsStoredFailedStepsAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		var runs = factory.Services.GetRequiredService<ISyncRunStore>();
		var from = Window.AddDays(-6);
		const string steps = """[{"endpoint":"sleep","day":"2026-12-09","kind":"ServerError","status":503},{"endpoint":"profile gear","day":null,"kind":"Rejected","status":null}]""";
		const string damaged = """[{"endpoint":"hrv","day":"12/09/2026","kind":"Transport","status":"x"},{"kind":"Rejected"},7]""";
		var seeded = new List<(long Id, bool Picked)>();
		var stored = await FinishAsync(runs, from, new SyncRunFinish(SyncRunStatus.Partial, null, 1, 0, 2, "{}", "2 failures; first: ServerError at sleep 2026-12-09", FailedStepsJson: steps), seeded);
		var none = await FinishAsync(runs, from, new SyncRunFinish(SyncRunStatus.Succeeded, null, 3, 0, 0, "{}", null), seeded);
		var notAList = await FinishAsync(runs, from, new SyncRunFinish(SyncRunStatus.Partial, null, 0, 0, 1, "{}", "1 failures; first: Rejected at hrv 2026-12-09", FailedStepsJson: """{"endpoint":"hrv"}"""), seeded);
		var broken = await FinishAsync(runs, from, new SyncRunFinish(SyncRunStatus.Partial, null, 0, 0, 3, "{}", "3 failures; first: Transport at hrv 2026-12-09", FailedStepsJson: damaged), seeded);
		var skipped = await runs.AddSkippedRunAsync(SyncTrigger.Schedule, "Expired", null, TestContext.Current.CancellationToken);
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri("/api/sync/runs", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = (await ReadAsync(response)).ToDictionary(r => r!["id"]!.GetValue<long>(), r => r!.AsObject());
		JsonNode.DeepEquals(json[stored]["failedSteps"], JsonNode.Parse(steps)).ShouldBeTrue();
		json[none]["failedSteps"]!.AsArray().ShouldBeEmpty();
		json[notAList]["failedSteps"]!.AsArray().ShouldBeEmpty();
		JsonNode.DeepEquals(json[broken]["failedSteps"], JsonNode.Parse("""[{"endpoint":"hrv","day":null,"kind":"Transport","status":null}]""")).ShouldBeTrue();
		json[skipped.Id]["failedSteps"]!.AsArray().ShouldBeEmpty();
	}

	private static HttpClient CreateClient(AutonomicsWebApplicationFactory factory) =>
		factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

	private static async Task<JsonArray> ReadAsync(HttpResponseMessage response)
	{
		var json = await response.Content.ReadFromJsonAsync<JsonArray>(TestContext.Current.CancellationToken);
		json.ShouldNotBeNull();
		return json;
	}

	/// <summary>Records a finished run and whether <see cref="ISyncRunStore.GetLastStopAsync"/> moved to it.</summary>
	private async Task<long> FinishAsync(ISyncRunStore runs, DateOnly from, SyncRunFinish finish, List<(long Id, bool Picked)> seeded)
	{
		var token = TestContext.Current.CancellationToken;
		_time.Advance(TimeSpan.FromMinutes(1));
		var before = await runs.GetLastStopAsync(token);
		var run = await runs.StartRunAsync(SyncTrigger.Schedule, from, Window, "Connected", token);
		_time.Advance(TimeSpan.FromMinutes(1));
		await runs.FinishRunAsync(run.Id, finish, token);
		seeded.Add((run.Id, await runs.GetLastStopAsync(token) != before));
		return run.Id;
	}

	/// <summary>Seeds three runs five minutes apart (oldest first); the clock ends on the newest run's finish.</summary>
	private async Task<long[]> SeedAsync(AutonomicsWebApplicationFactory factory)
	{
		var runs = factory.Services.GetRequiredService<ISyncRunStore>();
		var token = TestContext.Current.CancellationToken;
		var resume = Window.AddDays(-6);
		var first = await runs.StartRunAsync(SyncTrigger.Schedule, resume, Window, "Connected", token);
		await runs.FinishRunAsync(first.Id, new SyncRunFinish(SyncRunStatus.Partial, null, 2, 0, 1, "{}", "1 failure"), token);
		_time.Advance(TimeSpan.FromMinutes(5));
		var second = await runs.StartRunAsync(SyncTrigger.Manual, resume, Window, "Connected", token);
		await runs.FinishRunAsync(second.Id, new SyncRunFinish(SyncRunStatus.Succeeded, null, 3, 1, 0, "{}", null), token);
		_time.Advance(TimeSpan.FromMinutes(5));
		var third = await runs.StartRunAsync(SyncTrigger.CatchUp, resume, Window, "Connected", token);
		await runs.FinishRunAsync(third.Id, new SyncRunFinish(SyncRunStatus.Failed, null, 0, 0, 1, "{}", "ServerError at steps 2026-12-09"), token);
		return [first.Id, second.Id, third.Id];
	}
}
