using System.Text.Json.Nodes;

using Autonomics.Garmin.Connect;
using Autonomics.Models;
using Autonomics.Storage;
using Autonomics.Testing;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Npgsql;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

/// <summary>
/// A sync in Development with <c>Sync:Source = mock</c> (real Postgres, scripted Garmin): it tags what it writes <c>mock</c> and never touches a row of another source.
/// </summary>
public sealed class MockSyncComponentTests(PostgresFixture postgres)
{
	private const long RunId = 90000000010;

	[Fact]
	public async Task MockSyncShouldNotOverwriteArchiveRowsAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres, mock: true);
		var sampleSteps = GarminSamples.Text("metrics", "steps", "2026-12-06.json");
		sampleSteps.ShouldNotContain("\"steps\": 66");

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Succeeded);
		var archive = await harness.ReadAllAsync("SELECT endpoint, payload::text, source, fetched_at FROM garmin_daily_raw WHERE date = '2026-12-06' AND endpoint IN ('steps', 'stats_and_body') ORDER BY endpoint");
		archive.Select(r => (string)r[2]).ShouldBe(["archive", "archive"]);
		archive.Single(r => (string)r[0] == "steps")[1].ShouldBe("[{\"steps\": 66}]");
		((DateTime)archive[0][3]).ShouldBe(new DateTime(2026, 12, 7, 0, 0, 0, DateTimeKind.Utc));
		(await harness.CountAsync("SELECT count(*) FROM garmin_daily_raw WHERE date = '2026-12-06' AND source <> 'archive'")).ShouldBe(GarminDailyEndpoints.All.Count - 2);
		var counts = (await harness.CountsOfAsync(run.Id))["daily"]!["steps"]!;
		counts["stored"]!.GetValue<int>().ShouldBe(6);
	}

	[Fact]
	public async Task MockSyncShouldStoreUnseededDaysAsMockAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres, mock: true);

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Succeeded);
		(await harness.ReadAllAsync("SELECT DISTINCT source FROM garmin_daily_raw WHERE date <> '2026-12-06'")).Select(r => (string)r[0]).ShouldBe(["mock"]);
		(await harness.CountAsync("SELECT count(*) FROM garmin_daily_raw WHERE date = '2026-12-09' AND source = 'mock'")).ShouldBe(GarminDailyEndpoints.All.Count);
		(await harness.ReadAsync($"SELECT source FROM sync_runs WHERE id = {run.Id}"))[0].ShouldBe("mock");
	}

	[Fact]
	public async Task MockSyncShouldNotTouchArchiveProfilesAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres, mock: true);
		foreach (var kind in GarminProfileKinds.All)
		{
			await harness.ExecuteAsync($"INSERT INTO garmin_profile_raw VALUES ('{kind}', '{{\"seeded\": \"{kind}\"}}', '2026-12-07T00:00:00Z', 'archive')");
		}

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Succeeded);
		var rows = await harness.ReadAllAsync("SELECT kind, payload->>'seeded', source FROM garmin_profile_raw ORDER BY kind");
		rows.Count.ShouldBe(GarminProfileKinds.All.Count);
		rows.ShouldAllBe(r => (string)r[2] == "archive" && (string)r[1] == (string)r[0]);
		var profile = (await harness.CountsOfAsync(run.Id))["profile"]!;
		GarminProfileKinds.All.ShouldAllBe(kind => profile[kind]!["stored"]!.GetValue<int>() == 0);
	}

	[Fact]
	public async Task MockActivityAndBlobShouldBeTaggedMockAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres, mock: true);
		harness.Garmin.Session.Activities.Add(SyncHarness.Meta(RunId, "2026-12-07 08:00:00"));
		harness.Garmin.Session.Download = id => id == RunId ? new GarminFetched<byte[]>(GarminSamples.Bytes($"{id}.zip")) : null;

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Succeeded);
		run.ActivitiesAdded.ShouldBe(1);
		(await harness.ReadAsync($"SELECT source FROM garmin_activity_raw WHERE activity_id = {RunId}"))[0].ShouldBe("mock");
		await using var blobs = await harness.Services.GetRequiredService<IDbContextFactory<BlobDbContext>>().CreateDbContextAsync(TestContext.Current.CancellationToken);
		(await blobs.ActivityFitBlobs.SingleAsync(TestContext.Current.CancellationToken)).Source.ShouldBe("mock");
	}

	[Fact]
	public async Task MockSyncShouldNotUpdateAnArchiveActivityAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres, mock: true);
		await harness.SeedKnownActivityAsync(RunId);
		var before = (await harness.ReadAsync($"SELECT meta::text FROM garmin_activity_raw WHERE activity_id = {RunId}"))[0];
		var edited = JsonNode.Parse(GarminSamples.Text($"{RunId}_meta.json"))!.AsObject();
		edited["activityName"] = "edited by the mock";
		harness.Garmin.Session.Activities.Add(new GarminActivityMeta(RunId, edited.ToJsonString()));

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Succeeded);
		(await harness.ReadAsync($"SELECT meta::text, source FROM garmin_activity_raw WHERE activity_id = {RunId}")).ShouldBe([before, "archive"]);
		(await harness.CountsOfAsync(run.Id))["activities"]!["updated"]!.GetValue<int>().ShouldBe(0);
	}

	[Fact]
	public async Task MockSyncShouldNotTouchRealSyncRowsAsync()
	{
		// Arrange: what a restored production backup holds, next to what the mock would write over it.
		await using var harness = await SyncHarness.CreateAsync(postgres, mock: true);
		await harness.ExecuteAsync("INSERT INTO garmin_daily_raw VALUES ('2026-12-08', 'steps', '[{\"real\": 1}]', '2026-12-08T20:00:00Z', 'sync')");
		await harness.ExecuteAsync("INSERT INTO garmin_profile_raw VALUES ('gear', '[{\"real\": 1}]', '2026-12-08T20:00:00Z', 'sync')");
		await harness.SeedKnownActivityAsync(RunId);
		await harness.ExecuteAsync($"UPDATE garmin_activity_raw SET source = 'sync' WHERE activity_id = {RunId}");
		var before = (await harness.ReadAsync($"SELECT meta::text FROM garmin_activity_raw WHERE activity_id = {RunId}"))[0];
		var edited = JsonNode.Parse(GarminSamples.Text($"{RunId}_meta.json"))!.AsObject();
		edited["activityName"] = "edited by the mock";
		harness.Garmin.Session.Activities.Add(new GarminActivityMeta(RunId, edited.ToJsonString()));

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Succeeded);
		(await harness.ReadAsync("SELECT payload::text, source FROM garmin_daily_raw WHERE date = '2026-12-08' AND endpoint = 'steps'")).ShouldBe(["[{\"real\": 1}]", "sync"]);
		(await harness.ReadAsync("SELECT payload::text, source FROM garmin_profile_raw WHERE kind = 'gear'")).ShouldBe(["[{\"real\": 1}]", "sync"]);
		(await harness.ReadAsync($"SELECT meta::text, source FROM garmin_activity_raw WHERE activity_id = {RunId}")).ShouldBe([before, "sync"]);
		(await harness.CountsOfAsync(run.Id))["activities"]!["updated"]!.GetValue<int>().ShouldBe(0);
	}

	[Fact]
	public async Task MockRunsShouldNotMoveTheSyncCursorAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		await harness.ExecuteAsync("INSERT INTO sync_runs (trigger, status, started_at, finished_at, window_from, window_to, source) VALUES ('manual', 'succeeded', '2026-12-09T09:00:00Z', '2026-12-09T09:05:00Z', '2026-12-08', '2026-12-09', 'mock')");

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Succeeded);
		(await harness.ReadAsync($"SELECT window_from, window_to, source FROM sync_runs WHERE id = {run.Id}")).ShouldBe([new DateOnly(2026, 12, 3), new DateOnly(2026, 12, 9), "sync"]);
	}

	[Fact]
	public async Task MockRateLimitShouldNotCoolDownTheRealSyncAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		await harness.ExecuteAsync("INSERT INTO sync_runs (trigger, status, started_at, finished_at, error, source) VALUES ('manual', 'failed', '2026-12-09T09:50:00Z', '2026-12-09T09:55:00Z', 'RateLimited at steps 2026-12-09', 'mock')");

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Succeeded);
		run.Error.ShouldBeNull();
	}

	[Fact]
	public async Task RealRateLimitShouldNotCoolDownTheMockSyncAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres, mock: true);
		await harness.ExecuteAsync("INSERT INTO sync_runs (trigger, status, started_at, finished_at, error, source) VALUES ('manual', 'failed', '2026-12-09T09:50:00Z', '2026-12-09T09:55:00Z', 'RateLimited at steps 2026-12-09', 'sync')");

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Succeeded);
	}

	[Fact]
	public async Task SyncRunsShouldNotMoveTheMockCursorAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres, mock: true);
		await harness.ExecuteAsync("INSERT INTO sync_runs (trigger, status, started_at, finished_at, window_from, window_to, source) VALUES ('manual', 'succeeded', '2026-12-09T09:00:00Z', '2026-12-09T09:05:00Z', '2026-12-08', '2026-12-09', 'sync')");

		// Act
		var run = await harness.RunAsync();

		// Assert
		(await harness.ReadAsync($"SELECT window_from, window_to, source FROM sync_runs WHERE id = {run.Id}")).ShouldBe([new DateOnly(2026, 12, 3), new DateOnly(2026, 12, 9), "mock"]);
	}

	[Theory]
	[InlineData("mock")]
	[InlineData("sync")]
	public async Task BlobStoreShouldWriteTheConfiguredSourceToTheBlobDatabaseAsync(string source)
	{
		// Arrange
		var connection = await postgres.CreateBlobDatabaseAsync();
		var services = new ServiceCollection();
		services.AddDbContextFactory<BlobDbContext>(options => options.UseNpgsql(connection));
		await using var provider = services.BuildServiceProvider();
		var store = new ActivityFitBlobStore(provider.GetRequiredService<IDbContextFactory<BlobDbContext>>(), new FakeTimeProvider(), Microsoft.Extensions.Options.Options.Create(new SyncSourceOptions { Source = source }));

		// Act
		var sha = await store.AddAsync(7, [1, 2, 3], TestContext.Current.CancellationToken);

		// Assert
		await using var data = NpgsqlDataSource.Create(connection);
		await using var command = data.CreateCommand("SELECT source FROM activity_fit_blobs WHERE sha256 = @sha");
		command.Parameters.AddWithValue("sha", sha);
		(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken)).ShouldBe(source);
	}
}
