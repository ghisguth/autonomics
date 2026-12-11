using System.Net;
using System.Text.Json.Nodes;

using Autonomics.Models;
using Autonomics.Storage;
using Autonomics.Testing;

using Microsoft.AspNetCore.Mvc.Testing;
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

	private static HttpClient CreateClient(AutonomicsWebApplicationFactory factory) =>
		factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

	private static async Task<JsonArray> ReadAsync(HttpResponseMessage response)
	{
		var json = await response.Content.ReadFromJsonAsync<JsonArray>(TestContext.Current.CancellationToken);
		json.ShouldNotBeNull();
		return json;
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
