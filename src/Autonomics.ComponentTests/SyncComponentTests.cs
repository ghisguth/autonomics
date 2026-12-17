using System.Text.Json.Nodes;

using Autonomics.Garmin;
using Autonomics.Garmin.Auth;
using Autonomics.Garmin.Connect;
using Autonomics.Models;
using Autonomics.Projections;
using Autonomics.Storage;
using Autonomics.Sync;
using Autonomics.Testing;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

/// <summary>
/// The sync service end to end: the real app over real Postgres (the shared fixture), a scripted Garmin client that serves the committed sample
/// payloads, a fake clock, and rows read back from the database. Expected values are read from the sample files, never typed here.
/// </summary>
public sealed class SyncComponentTests(PostgresFixture postgres)
{
	private const long RunId = 90000000010;
	private const long StrengthId = 90000000011;
	private const string HrvToday = "daily hrv 2026-12-09";

	[Fact]
	public async Task PartialDayShouldBeReplacedAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		var sampleSteps = GarminSamples.Text("metrics", "steps", "2026-12-06.json");
		var sampleTotal = JsonNode.Parse(GarminSamples.Text("metrics", "stats_and_body", "2026-12-06.json"))!["totalSteps"]!.GetValue<int>();

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Succeeded);
		var steps = await harness.ReadAsync("SELECT payload::text, source FROM garmin_daily_raw WHERE date = '2026-12-06' AND endpoint = 'steps'");
		JsonNode.DeepEquals(JsonNode.Parse((string)steps[0]), JsonNode.Parse(sampleSteps)).ShouldBeTrue();
		steps[1].ShouldBe("sync");
		(await harness.ReadAsync("SELECT steps FROM daily_wellness WHERE date = '2026-12-06'"))[0].ShouldBe(sampleTotal);
		sampleTotal.ShouldNotBe(66);
		run.DailyUpserts.ShouldBe(7 * GarminDailyEndpoints.All.Count);
		(await harness.ReadAsync($"SELECT window_from, window_to, auth_status FROM sync_runs WHERE id = {run.Id}")).ShouldBe([new DateOnly(2026, 12, 3), new DateOnly(2026, 12, 9), "Connected"]);
	}

	[Fact]
	public async Task EmptyPayloadShouldKeepTheStoredRowAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		await harness.ExecuteAsync("INSERT INTO garmin_daily_raw VALUES ('2026-12-06', 'hydration', '{\"valueInML\": 1500}', '2026-12-07T00:00:00Z', 'archive')");
		harness.Garmin.Session.Daily = (key, _) => key == "hydration" ? new GarminFetched<string>("{}") : null;

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Succeeded);
		(await harness.ReadAllAsync("SELECT date, payload->>'valueInML', source FROM garmin_daily_raw WHERE endpoint = 'hydration'")).Select(r => (string)r[1]).ShouldBe(["1500"]);
		(await harness.ReadAsync("SELECT source FROM garmin_daily_raw WHERE endpoint = 'hydration'"))[0].ShouldBe("archive");
		var daily = (await harness.CountsOfAsync(run.Id))["daily"]!["hydration"]!;
		daily["empty"]!.GetValue<int>().ShouldBe(7);
		daily["stored"]!.GetValue<int>().ShouldBe(0);
	}

	[Fact]
	public async Task GearEmptyListShouldBeStoredAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Succeeded);
		(await harness.ReadAsync("SELECT payload::text, source FROM garmin_profile_raw WHERE kind = 'gear'")).ShouldBe(["[]", "sync"]);
		(await harness.CountAsync("SELECT count(*) FROM garmin_profile_raw")).ShouldBe(GarminProfileKinds.All.Count);
		(await harness.CountsOfAsync(run.Id))["profile"]!["gear"]!["stored"]!.GetValue<int>().ShouldBe(1);
	}

	[Fact]
	public async Task SecondRunTheSameDayShouldFetchTodayAndYesterdayAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		var first = await harness.RunAsync();
		var before = harness.Garmin.Session.Requests.Count;
		harness.Time.Advance(TimeSpan.FromHours(1));

		// Act
		var second = await harness.RunAsync();

		// Assert
		first.Status.ShouldBe(SyncRunStatus.Succeeded);
		second.Status.ShouldBe(SyncRunStatus.Succeeded);
		var requests = harness.Garmin.Session.Requests.Skip(before).ToList();
		requests.Where(r => r.StartsWith("daily ", StringComparison.Ordinal)).Select(r => r[^10..]).Distinct().ShouldBe(["2026-12-10", "2026-12-09", "2026-12-08"]);
		requests.Count(r => r.StartsWith("daily ", StringComparison.Ordinal)).ShouldBe(1 + (2 * GarminDailyEndpoints.All.Count));
		(await harness.ReadAsync($"SELECT window_from, window_to FROM sync_runs WHERE id = {second.Id}")).ShouldBe([new DateOnly(2026, 12, 8), new DateOnly(2026, 12, 9)]);
	}

	[Fact]
	public async Task ProbeShouldNotFetchWhileAtHomeAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Succeeded);
		harness.Garmin.Session.Requests.Where(r => r.EndsWith(" 2026-12-10", StringComparison.Ordinal)).ShouldBe(["daily sleep 2026-12-10"]);
		(await harness.CountAsync("SELECT count(*) FROM garmin_daily_raw WHERE date = '2026-12-10'")).ShouldBe(0);
	}

	[Fact]
	public async Task ProbeShouldFetchTheDayTheWatchWokeOnAsync()
	{
		// Arrange: 21 hours on is 2026-12-10T07:00Z, still 2026-12-09 in Los Angeles, so the window ends on the 9th and the probe day is the 10th.
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Time.Advance(TimeSpan.FromHours(21));
		var probeDay = new DateOnly(2026, 12, 10);
		var sample = JsonNode.Parse(GarminSamples.Text("metrics", "sleep", "2026-12-06.json"))!.AsObject();
		var dto = sample["dailySleepDTO"]!.AsObject();
		dto["sleepEndTimestampLocal"] = new DateTimeOffset(2026, 12, 10, 7, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();
		dto["sleepEndTimestampGMT"] = new DateTimeOffset(2026, 12, 10, 6, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();
		var wake = sample.ToJsonString();
		harness.Garmin.Session.Daily = (key, day) => key == "sleep" && day == probeDay ? new GarminFetched<string>(wake) : null;

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Succeeded);
		run.DailyUpserts.ShouldBe(8 * GarminDailyEndpoints.All.Count);
		var probeDayRequests = harness.Garmin.Session.Requests.Where(r => r.EndsWith(" 2026-12-10", StringComparison.Ordinal)).ToList();
		probeDayRequests.Count.ShouldBe(21);
		probeDayRequests[0].ShouldBe("daily sleep 2026-12-10");
		probeDayRequests.Skip(1).ShouldBe([.. GarminDailyEndpoints.All.Select(e => $"daily {e} 2026-12-10")]);
		(await harness.CountAsync("SELECT count(*) FROM garmin_daily_raw WHERE date = '2026-12-10'")).ShouldBe(20);
		(await harness.CountAsync("SELECT count(*) FROM daily_wellness WHERE date = '2026-12-10'")).ShouldBe(1);
		(await harness.ReadAsync($"SELECT window_from, window_to FROM sync_runs WHERE id = {run.Id}")).ShouldBe([new DateOnly(2026, 12, 3), new DateOnly(2026, 12, 9)]);

		// The next run's window ends on the stored watch day.
		harness.Time.Advance(TimeSpan.FromDays(1));
		var second = await harness.RunAsync();
		second.Status.ShouldBe(SyncRunStatus.Succeeded);
		(await harness.ReadAsync($"SELECT window_to FROM sync_runs WHERE id = {second.Id}")).ShouldBe([new DateOnly(2026, 12, 10)]);
	}

	[Fact]
	public async Task NewActivitiesShouldBeStoredOldestFirstWithTheirBlobAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		await harness.SeedKnownActivityAsync(StrengthId);
		var newest = SyncHarness.Meta(90000000012, "2026-12-07 08:00:00");
		var known = new GarminActivityMeta(StrengthId, GarminSamples.Text($"{StrengthId}_meta.json"));
		var lateUpload = new GarminActivityMeta(RunId, GarminSamples.Text($"{RunId}_meta.json"));
		harness.Garmin.Session.Activities.AddRange([newest, known, lateUpload]);
		harness.Garmin.Session.Download = id => id is RunId or StrengthId ? new GarminFetched<byte[]>(GarminSamples.Bytes($"{id}.zip")) : null;

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Succeeded);
		run.ActivitiesAdded.ShouldBe(2);
		harness.Garmin.Session.Requests.Where(r => r.StartsWith("download ", StringComparison.Ordinal)).ShouldBe(["download 90000000010", "download 90000000012"]);
		var sample = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(GarminSamples.Bytes($"{RunId}.zip")));
		var raw = await harness.ReadAsync($"SELECT fit_sha256, source FROM garmin_activity_raw WHERE activity_id = {RunId}");
		raw.ShouldBe([sample, "sync"]);
		(await harness.Services.GetRequiredService<IActivityFitBlobStore>().GetSha256Async(RunId, TestContext.Current.CancellationToken)).ShouldBe(sample);
		(await harness.ReadAllAsync("SELECT activity_id FROM activities ORDER BY activity_id")).Select(r => (long)r[0]).ShouldBe([RunId, StrengthId, 90000000012L]);
		var counts = (await harness.CountsOfAsync(run.Id))["activities"]!;
		counts["listed"]!.GetValue<int>().ShouldBe(3);
		counts["added"]!.GetValue<int>().ShouldBe(2);
		counts["updated"]!.GetValue<int>().ShouldBe(0);
	}

	[Fact]
	public async Task FailedDownloadShouldHaltNewerActivitiesAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		await harness.SeedKnownActivityAsync(StrengthId);
		var known = new GarminActivityMeta(StrengthId, GarminSamples.Text($"{StrengthId}_meta.json"));
		harness.Garmin.Session.Activities.AddRange([SyncHarness.Meta(90000000014, "2026-12-07 08:00:00"), SyncHarness.Meta(90000000013, "2026-12-06 08:00:00"), SyncHarness.Meta(90000000012, "2026-12-05 08:00:00"), known]);
		harness.Garmin.Session.Download = id => id == 90000000013 ? new GarminFetchFailed<byte[]>(GarminFetchFailure.Transport, null) : null;

		// Act
		var first = await harness.RunAsync();
		harness.Garmin.Session.Download = _ => null;
		harness.Time.Advance(TimeSpan.FromHours(1));
		var second = await harness.RunAsync();

		// Assert
		first.Status.ShouldBe(SyncRunStatus.Partial);
		first.ActivitiesAdded.ShouldBe(1);
		first.Error.ShouldBe("1 failures; first: Transport at download 90000000013");
		second.Status.ShouldBe(SyncRunStatus.Succeeded);
		second.ActivitiesAdded.ShouldBe(2);
		(await harness.ReadAllAsync("SELECT activity_id FROM garmin_activity_raw ORDER BY activity_id")).Select(r => (long)r[0]).ShouldBe([StrengthId, 90000000012L, 90000000013L, 90000000014L]);
		harness.Garmin.Session.Requests.Where(r => r.StartsWith("download ", StringComparison.Ordinal)).ShouldBe(["download 90000000012", "download 90000000013", "download 90000000013", "download 90000000014"]);
	}

	[Fact]
	public async Task ActivityPagingShouldStopAfterAPageWithAKnownIdAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		await harness.SeedKnownActivityAsync(StrengthId);
		var known = new GarminActivityMeta(StrengthId, await File.ReadAllTextAsync(GarminSamples.Path($"{StrengthId}_meta.json"), TestContext.Current.CancellationToken));
		harness.Garmin.Session.Activities.AddRange(Enumerable.Range(0, 99).Select(i => SyncHarness.Meta(91000000100 - i, "2026-12-07 08:00:00")));
		harness.Garmin.Session.Activities.Add(known);
		harness.Garmin.Session.Activities.Add(SyncHarness.Meta(91000000001, "2026-12-01 08:00:00"));

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Succeeded);
		run.ActivitiesAdded.ShouldBe(99);
		harness.Garmin.Session.Requests.Where(r => r.StartsWith("activities ", StringComparison.Ordinal)).ShouldBe(["activities 0"]);
		(await harness.CountAsync("SELECT count(*) FROM garmin_activity_raw WHERE activity_id = 91000000001")).ShouldBe(0);
	}

	[Fact]
	public async Task ActivityPagingShouldContinueWhileNoIdIsKnownAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		await harness.SeedKnownActivityAsync(StrengthId);
		var known = new GarminActivityMeta(StrengthId, await File.ReadAllTextAsync(GarminSamples.Path($"{StrengthId}_meta.json"), TestContext.Current.CancellationToken));
		harness.Garmin.Session.Activities.AddRange(Enumerable.Range(0, 100).Select(i => SyncHarness.Meta(91000000100 - i, "2026-12-07 08:00:00")));
		harness.Garmin.Session.Activities.Add(known);

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Succeeded);
		run.ActivitiesAdded.ShouldBe(100);
		harness.Garmin.Session.Requests.Where(r => r.StartsWith("activities ", StringComparison.Ordinal)).ShouldBe(["activities 0", "activities 100"]);
	}

	[Fact]
	public async Task NoActivityRowsShouldStopAtTheWindowStartAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.Session.Activities.AddRange([
			new GarminActivityMeta(StrengthId, await File.ReadAllTextAsync(GarminSamples.Path($"{StrengthId}_meta.json"), TestContext.Current.CancellationToken)),
			new GarminActivityMeta(RunId, await File.ReadAllTextAsync(GarminSamples.Path($"{RunId}_meta.json"), TestContext.Current.CancellationToken)),
		]);
		harness.Garmin.Session.Download = id => new GarminFetched<byte[]>(GarminSamples.Bytes($"{id}.zip"));

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Succeeded);
		run.ActivitiesAdded.ShouldBe(1);
		(await harness.ReadAllAsync("SELECT activity_id FROM garmin_activity_raw")).Select(r => (long)r[0]).ShouldBe([StrengthId]);
		harness.Garmin.Session.Requests.ShouldNotContain($"download {RunId}");
	}

	[Fact]
	public async Task BlobWriteFailureShouldLeaveNoRawRowAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres, configure: services =>
		{
			services.RemoveAll<IActivityFitBlobStore>();
			services.AddSingleton<IActivityFitBlobStore, ThrowingBlobStore>();
		});
		await harness.ExecuteAsync("INSERT INTO garmin_activity_raw VALUES (90000000011, '{}'::jsonb, NULL, '2026-12-04 14:03:36', '2026-12-08T00:00:00Z', 'archive')");
		harness.Garmin.Session.Activities.AddRange([SyncHarness.Meta(90000000012, "2026-12-05 08:00:00"), SyncHarness.Meta(StrengthId, "2026-12-04 14:03:36")]);

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Partial);
		run.ActivitiesAdded.ShouldBe(0);
		run.Error.ShouldBe("1 failures; first: StoreFailed at download 90000000012");
		(await harness.CountAsync("SELECT count(*) FROM garmin_activity_raw WHERE activity_id = 90000000012")).ShouldBe(0);
	}

	[Fact]
	public async Task EditedActivityShouldUpdateMetaAndProjectionAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		await harness.SeedKnownActivityAsync(StrengthId);
		await harness.Services.GetRequiredService<ReprocessService>().RunAsync(new ReprocessRequest { Scope = ReprocessScope.Activities }, TestContext.Current.CancellationToken);
		var sampleName = (string)(await harness.ReadAsync($"SELECT name FROM activities WHERE activity_id = {StrengthId}"))[0];
		harness.Garmin.Session.Activities.Add(SyncHarness.Meta(StrengthId, "2026-12-04 14:03:36", "Renamed on Garmin"));
		var sha = (string)(await harness.ReadAsync($"SELECT fit_sha256 FROM garmin_activity_raw WHERE activity_id = {StrengthId}"))[0];

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Succeeded);
		run.ActivitiesAdded.ShouldBe(0);
		sampleName.ShouldNotBe("Renamed on Garmin");
		(await harness.ReadAsync($"SELECT meta->>'activityName', fit_sha256, source FROM garmin_activity_raw WHERE activity_id = {StrengthId}")).ShouldBe(["Renamed on Garmin", sha, "sync"]);
		(await harness.ReadAsync($"SELECT name FROM activities WHERE activity_id = {StrengthId}"))[0].ShouldBe("Renamed on Garmin");
		(await harness.CountsOfAsync(run.Id))["activities"]!["updated"]!.GetValue<int>().ShouldBe(1);
		harness.Garmin.Session.Requests.ShouldNotContain(r => r.StartsWith("download ", StringComparison.Ordinal));
	}

	[Fact]
	public async Task RateLimitShouldStopFailAndReplanTheSameWindowAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.Session.Daily = (key, day) => key == "hrv" && day == new DateOnly(2026, 12, 9) ? new GarminFetchFailed<string>(GarminFetchFailure.RateLimited, null) : null;

		// Act
		var first = await harness.RunAsync();
		var requestsAfterStop = harness.Garmin.Session.Requests;
		var projectedAfterStop = await harness.CountAsync("SELECT count(*) FROM daily_wellness WHERE date = '2026-12-09'");
		harness.Time.Advance(TimeSpan.FromMinutes(31));
		harness.Garmin.Session.Daily = (_, _) => null;
		harness.Garmin.Session.Stopped = null;
		var second = await harness.RunAsync();

		// Assert
		first.Status.ShouldBe(SyncRunStatus.Failed);
		first.Error.ShouldBe("RateLimited at hrv 2026-12-09");
		requestsAfterStop[^1].ShouldBe(HrvToday);
		requestsAfterStop.Count(r => r == HrvToday).ShouldBe(1);
		projectedAfterStop.ShouldBe(1);
		second.Status.ShouldBe(SyncRunStatus.Succeeded);
		var windows = await harness.ReadAllAsync("SELECT window_from, window_to FROM sync_runs ORDER BY id");
		windows.Count.ShouldBe(2);
		windows[1].ShouldBe(windows[0]);
	}

	[Fact]
	public async Task CoolDownShouldSkipAfterARateLimitAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.Session.Daily = (key, day) => key == "hrv" && day == new DateOnly(2026, 12, 9) ? new GarminFetchFailed<string>(GarminFetchFailure.Blocked, null) : null;
		var first = await harness.RunAsync();
		var requests = harness.Garmin.Session.Requests.Count;
		harness.Time.Advance(TimeSpan.FromMinutes(29));
		harness.Garmin.Session.Daily = (_, _) => null;
		harness.Garmin.Session.Stopped = null;

		// Act
		var skipped = await harness.Sync.StartAsync(SyncTrigger.Manual, TestContext.Current.CancellationToken);
		var requestsWhileCooling = harness.Garmin.Session.Requests.Count;
		harness.Time.Advance(TimeSpan.FromMinutes(2));
		var later = await harness.RunAsync();

		// Assert
		first.Error.ShouldBe("Blocked at hrv 2026-12-09");
		var row = skipped.ShouldBeOfType<SyncSkipped>().Run;
		row.Status.ShouldBe(SyncRunStatus.Skipped);
		row.Error.ShouldBe("CoolingDown");
		requestsWhileCooling.ShouldBe(requests);
		harness.Garmin.OpenCalls.ShouldBe(2);
		later.Status.ShouldBe(SyncRunStatus.Succeeded);
	}

	[Fact]
	public async Task CoolDownShouldSkipAfterAnOutageAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.Session.Daily = (key, day) => key == "stats_and_body" && day == new DateOnly(2026, 12, 9) ? new GarminFetchFailed<string>(GarminFetchFailure.Outage, null) : null;
		var first = await harness.RunAsync();
		var requests = harness.Garmin.Session.Requests.Count;
		harness.Time.Advance(TimeSpan.FromMinutes(29));
		harness.Garmin.Session.Daily = (_, _) => null;
		harness.Garmin.Session.Stopped = null;

		// Act
		var skipped = await harness.Sync.StartAsync(SyncTrigger.Manual, TestContext.Current.CancellationToken);
		var requestsWhileCooling = harness.Garmin.Session.Requests.Count;
		harness.Time.Advance(TimeSpan.FromMinutes(2));
		var later = await harness.RunAsync();

		// Assert
		first.Status.ShouldBe(SyncRunStatus.Failed);
		first.Error.ShouldBe("Outage at stats_and_body 2026-12-09");
		var row = skipped.ShouldBeOfType<SyncSkipped>().Run;
		row.Status.ShouldBe(SyncRunStatus.Skipped);
		row.Error.ShouldBe("CoolingDown");
		requestsWhileCooling.ShouldBe(requests);
		later.Status.ShouldBe(SyncRunStatus.Succeeded);
	}

	[Fact]
	public async Task NotConnectedShouldRecordSkippedWithoutRequestsAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Session.Status = GarminAuthStatus.Expired;

		// Act
		var start = await harness.Sync.StartAsync(SyncTrigger.Schedule, TestContext.Current.CancellationToken);

		// Assert
		var row = start.ShouldBeOfType<SyncSkipped>().Run;
		row.Status.ShouldBe(SyncRunStatus.Skipped);
		harness.Garmin.OpenCalls.ShouldBe(0);
		harness.Garmin.Session.Requests.ShouldBeEmpty();
		(await harness.ReadAllAsync("SELECT status, auth_status, finished_at IS NOT NULL FROM sync_runs")).ShouldBe([["skipped", "Expired", true]]);
	}

	[Fact]
	public async Task OpenDeniedShouldSkipAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.OpenResult = new GarminConnectDenied(GarminAuthStatus.Expired);

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Skipped);
		harness.Garmin.Session.Requests.ShouldBeEmpty();
		(await harness.ReadAsync($"SELECT status, auth_status FROM sync_runs WHERE id = {run.Id}")).ShouldBe(["skipped", "Expired"]);
	}

	[Fact]
	public async Task UnavailableShouldFailAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.OpenResult = new GarminConnectUnavailable("TokenRefreshTransient");

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Failed);
		run.Error.ShouldBe("Unavailable");
		harness.Garmin.Session.Requests.ShouldBeEmpty();
	}

	[Fact]
	public async Task OpenFailedShouldFailEvenWhenTheStepSaysSuccessAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.OpenResult = new GarminConnectFailed(GarminFetchFailure.ServerError, new StepResult("social_profile", StepOutcome.Success, 500, BodyKind.Json, null, null, null, 12, null), RequestsSent: 1);

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Failed);
		run.Error.ShouldBe("ServerError at open");
		(await harness.CountsOfAsync(run.Id))["requests"]!.GetValue<int>().ShouldBe(1);
		JsonNode.DeepEquals(JsonNode.Parse((string)(await harness.ReadAsync($"SELECT failed_steps::text FROM sync_runs WHERE id = {run.Id}"))[0]), JsonNode.Parse("""[{"endpoint":"open","day":null,"kind":"ServerError","status":500}]""")).ShouldBeTrue();
	}

	[Fact]
	public async Task OpenFailedAfterARefreshShouldReportTheRequestsTheSessionSentAsync()
	{
		// Arrange: the opening 401 forced the run's one refresh and the re-sent open failed too: two requests went out.
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.OpenResult = new GarminConnectFailed(GarminFetchFailure.Unauthorized, new StepResult("social_profile", StepOutcome.Rejected, 401, BodyKind.Json, null, null, null, 12, null), RequestsSent: 2);

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Failed);
		run.Error.ShouldBe("Unauthorized at open");
		(await harness.CountsOfAsync(run.Id))["requests"]!.GetValue<int>().ShouldBe(2);
	}

	[Fact]
	public async Task DailyFailureShouldMakeThePartialRunAndGoOnAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.Session.Daily = (key, day) => key == "steps" && day == new DateOnly(2026, 12, 8) ? new GarminFetchFailed<string>(GarminFetchFailure.ServerError, null) : key == "hrv" ? new GarminNoData<string>() : null;

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Partial);
		run.Error.ShouldBe("1 failures; first: ServerError at steps 2026-12-08");
		(await harness.ReadAsync($"SELECT failures FROM sync_runs WHERE id = {run.Id}"))[0].ShouldBe(1);
		var counts = await harness.CountsOfAsync(run.Id);
		counts["daily"]!["steps"]!["failed"]!.GetValue<int>().ShouldBe(1);
		counts["daily"]!["steps"]!["stored"]!.GetValue<int>().ShouldBe(6);
		counts["daily"]!["hrv"]!["noData"]!.GetValue<int>().ShouldBe(7);
		counts["requests"]!.GetValue<int>().ShouldBe(harness.Garmin.Session.Requests.Count);
		run.DailyUpserts.ShouldBe((7 * GarminDailyEndpoints.All.Count) - 1 - 7);
	}

	[Fact]
	public async Task ConsecutiveServerErrorsShouldStopTheRunAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.Session.Daily = (_, _) => new GarminFetchFailed<string>(GarminFetchFailure.ServerError, null);

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Failed);
		run.Error.ShouldBe($"ServerError at {GarminDailyEndpoints.All[3]} 2026-12-09");
		var requests = harness.Garmin.Session.Requests;
		requests.Count(r => r.StartsWith("daily ", StringComparison.Ordinal)).ShouldBe(5);
		requests[^1].ShouldBe($"daily {GarminDailyEndpoints.All[3]} 2026-12-09");
		requests.ShouldNotContain(r => r.StartsWith("profile ", StringComparison.Ordinal));
		(await harness.ReadAsync($"SELECT failures FROM sync_runs WHERE id = {run.Id}"))[0].ShouldBe(4);
	}

	[Fact]
	public async Task ConsecutiveTransportFailuresShouldStopTheRunOnTheProfilesAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.Session.Profile = _ => new GarminFetchFailed<string>(GarminFetchFailure.Transport, null);
		harness.Garmin.Session.Daily = (key, _) => key == GarminDailyEndpoints.All[^1] ? new GarminFetchFailed<string>(GarminFetchFailure.Transport, null) : null;

		// Act
		var run = await harness.RunAsync();

		// Assert: the count runs across the phases, the last daily call of 2026-12-03 is the first of the five.
		run.Status.ShouldBe(SyncRunStatus.Failed);
		run.Error.ShouldBe($"Transport at profile {GarminProfileKinds.All[3]}");
		harness.Garmin.Session.Requests[^1].ShouldBe($"profile {GarminProfileKinds.All[3]}");
	}

	[Fact]
	public async Task RejectedBetweenOutagesShouldResetTheCountAsync()
	{
		// passes-at-base: guards the new stop against counting outages that are not consecutive
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		var calls = 0;
		harness.Garmin.Session.Daily = (_, _) =>
		{
			calls++;
			return calls switch
			{
				5 => new GarminFetchFailed<string>(GarminFetchFailure.Rejected, null),
				<= 9 => new GarminFetchFailed<string>(GarminFetchFailure.ServerError, null),
				_ => null,
			};
		};

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Partial);
		run.Error.ShouldBe($"8 failures; first: ServerError at {GarminDailyEndpoints.All[0]} 2026-12-09");
		harness.Garmin.Session.Requests.Count(r => r.StartsWith("daily ", StringComparison.Ordinal)).ShouldBe(1 + (7 * GarminDailyEndpoints.All.Count));
	}

	[Fact]
	public async Task FetchedAnswerBetweenOutagesShouldResetTheCountAsync()
	{
		// passes-at-base: guards the new stop against counting outages that are not consecutive
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		var calls = 0;
		harness.Garmin.Session.Daily = (_, _) =>
		{
			calls++;
			return calls is 5 or 6 ? null : calls <= 10 ? new GarminFetchFailed<string>(GarminFetchFailure.Transport, null) : null;
		};

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Partial);
		run.Error.ShouldBe($"7 failures; first: Transport at {GarminDailyEndpoints.All[0]} 2026-12-09");
	}

	[Fact]
	public async Task NoDataAnswerBetweenOutagesShouldResetTheCountAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		var calls = 0;
		harness.Garmin.Session.Daily = (_, _) =>
		{
			calls++;
			return calls switch
			{
				5 => new GarminNoData<string>(),
				<= 9 => new GarminFetchFailed<string>(GarminFetchFailure.ServerError, null),
				_ => null,
			};
		};

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Partial);
		run.Error.ShouldBe($"7 failures; first: ServerError at {GarminDailyEndpoints.All[0]} 2026-12-09");
	}

	[Theory]
	[InlineData("[]")]
	[InlineData("<not json")]
	[InlineData(null)]
	public async Task ProfileAnswerBetweenOutagesShouldResetTheCountAsync(string? answer)
	{
		// Arrange: the last four daily calls and the last three profile calls fail; the first profile answers in between.
		await using var harness = await SyncHarness.CreateAsync(postgres);
		var lastDay = new DateOnly(2026, 12, 3);
		var tail = GarminDailyEndpoints.All.Skip(GarminDailyEndpoints.All.Count - 4).ToList();
		harness.Garmin.Session.Daily = (key, day) => day == lastDay && tail.Contains(key) ? new GarminFetchFailed<string>(GarminFetchFailure.ServerError, null) : null;
		harness.Garmin.Session.Profile = kind => kind == GarminProfileKinds.All[0]
			? (answer is null ? new GarminNoData<string>() : new GarminFetched<string>(answer))
			: new GarminFetchFailed<string>(GarminFetchFailure.Transport, null);

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Partial);
		harness.Garmin.Session.Requests[^1].ShouldBe($"profile {GarminProfileKinds.All[3]}");
	}

	[Fact]
	public async Task OutageStopShouldFollowTheConfiguredLimitAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres, configure: services => services.Configure<SyncOptions>(o => o.MaxConsecutiveOutages = 2));
		harness.Garmin.Session.Daily = (_, _) => new GarminFetchFailed<string>(GarminFetchFailure.ServerError, null);

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Error.ShouldBe($"ServerError at {GarminDailyEndpoints.All[0]} 2026-12-09");
		harness.Garmin.Session.Requests.Count(r => r.StartsWith("daily ", StringComparison.Ordinal)).ShouldBe(2);
	}

	[Fact]
	public async Task FailedProbeShouldKeepTheRunSucceededAsync()
	{
		// Arrange: the sleep probe (tomorrow) fails once; every window day answers the sample.
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.Session.Daily = (_, day) => day == new DateOnly(2026, 12, 10) ? new GarminFetchFailed<string>(GarminFetchFailure.ServerError, null) : null;

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Succeeded);
		run.Error.ShouldBeNull();
		run.FailedSteps.Count.ShouldBe(0);
		(await harness.ReadAsync($"SELECT failed_steps::text FROM sync_runs WHERE id = {run.Id}"))[0].ShouldBe("[]");
		(await harness.CountsOfAsync(run.Id))["daily"]!["sleep"]!["failed"]!.GetValue<int>().ShouldBe(1);
		harness.Logs.Lines.ShouldContain(line => line.StartsWith("Warning Autonomics.Sync", StringComparison.Ordinal) && line.Contains("probe", StringComparison.Ordinal) && line.Contains("sleep 2026-12-10", StringComparison.Ordinal) && line.Contains("ServerError", StringComparison.Ordinal) && line.Contains("HTTP 0", StringComparison.Ordinal));
	}

	[Fact]
	public async Task ProbeRateLimitedStopShouldBeListedInTheFailedStepsAsync()
	{
		// Arrange: the sleep probe answers 429, which stops the session like any other call.
		await using var harness = await SyncHarness.CreateAsync(postgres);
		var step = new StepResult("api-get", StepOutcome.RateLimited, 429, BodyKind.Json, null, null, null, 5, null);
		harness.Garmin.Session.Daily = (_, day) => day == new DateOnly(2026, 12, 10) ? new GarminFetchFailed<string>(GarminFetchFailure.RateLimited, step) : null;

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Failed);
		run.Error.ShouldBe("RateLimited at sleep 2026-12-10");
		var steps = JsonNode.Parse((string)(await harness.ReadAsync($"SELECT failed_steps::text FROM sync_runs WHERE id = {run.Id}"))[0])!;
		JsonNode.DeepEquals(steps, JsonNode.Parse("""[{"endpoint":"sleep","day":"2026-12-10","kind":"RateLimited","status":429}]""")).ShouldBeTrue();
		run.FailedSteps.Count.ShouldBe(1);
		harness.Logs.Lines.ShouldContain(line => line.StartsWith("Warning Autonomics.Sync", StringComparison.Ordinal) && line.Contains("probe", StringComparison.Ordinal) && line.Contains("sleep 2026-12-10", StringComparison.Ordinal) && line.Contains("RateLimited", StringComparison.Ordinal) && line.Contains("HTTP 429", StringComparison.Ordinal));
	}

	[Fact]
	public async Task ProbeRefreshStopShouldBeListedInTheFailedStepsAsync()
	{
		// Arrange: the sleep probe 401s; the forced refresh Garmin answers with a rate limit, which stops the run.
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.Session.RefreshOnUnauthorized = new GarminAccessUnavailable("RateLimited");
		harness.Garmin.Session.Daily = (_, day) => day == new DateOnly(2026, 12, 10) ? new GarminFetchFailed<string>(GarminFetchFailure.Unauthorized, null) : null;

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Failed);
		run.Error.ShouldBe("RateLimited at refresh");
		var steps = JsonNode.Parse((string)(await harness.ReadAsync($"SELECT failed_steps::text FROM sync_runs WHERE id = {run.Id}"))[0])!;
		JsonNode.DeepEquals(steps, JsonNode.Parse("""[{"endpoint":"sleep","day":"2026-12-10","kind":"Unauthorized","status":null},{"endpoint":"refresh","day":null,"kind":"RateLimited","status":null}]""")).ShouldBeTrue();
		run.FailedSteps.Count.ShouldBe(2);
	}

	[Fact]
	public async Task FailedProbeShouldCountTowardTheOutageStopAsync()
	{
		// Arrange: the probe and the first daily call fail with a 5xx; with the limit at 2 the run stops at the daily call, never at the probe.
		await using var harness = await SyncHarness.CreateAsync(postgres, configure: services => services.Configure<SyncOptions>(o => o.MaxConsecutiveOutages = 2));
		var calls = 0;
		harness.Garmin.Session.Daily = (_, _) => ++calls <= 2 ? new GarminFetchFailed<string>(GarminFetchFailure.ServerError, null) : null;

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Failed);
		run.Error.ShouldBe($"ServerError at {GarminDailyEndpoints.All[0]} 2026-12-09");
		harness.Garmin.Session.Requests.Count(r => r.StartsWith("daily ", StringComparison.Ordinal)).ShouldBe(2);
		var steps = await harness.ReadAsync($"SELECT failed_steps::text FROM sync_runs WHERE id = {run.Id}");
		JsonNode.DeepEquals(JsonNode.Parse((string)steps[0]), JsonNode.Parse("""[{"endpoint":"summary","day":"2026-12-09","kind":"ServerError","status":null}]""")).ShouldBeTrue();
	}

	[Fact]
	public async Task RejectedProbeShouldNotResetTheOutageCountAsync()
	{
		// Arrange: an activity page fails with a 5xx (the count is 1); a Rejected probe must not reset it, so the first daily call stops the run.
		await using var harness = await SyncHarness.CreateAsync(postgres, configure: services => services.Configure<SyncOptions>(o => o.MaxConsecutiveOutages = 2));
		harness.Garmin.Session.Page = _ => new GarminFetchFailed<IReadOnlyList<GarminActivityMeta>>(GarminFetchFailure.ServerError, null);
		var calls = 0;
		harness.Garmin.Session.Daily = (_, _) => ++calls switch
		{
			1 => new GarminFetchFailed<string>(GarminFetchFailure.Rejected, null),
			2 => new GarminFetchFailed<string>(GarminFetchFailure.ServerError, null),
			_ => null,
		};

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Failed);
		run.Error.ShouldBe($"ServerError at {GarminDailyEndpoints.All[0]} 2026-12-09");
		harness.Garmin.Session.Requests.Count(r => r.StartsWith("daily ", StringComparison.Ordinal)).ShouldBe(2);
	}

	[Fact]
	public async Task PartialRunWithFailedDaysShouldResumeFromTheOldestAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		await SeedSuccessAsync(harness, "2026-11-20T18:00:00Z", new DateOnly(2026, 11, 20));
		harness.Garmin.Session.Daily = (_, day) => day <= new DateOnly(2026, 12, 3) ? new GarminFetchFailed<string>(GarminFetchFailure.Rejected, null) : null;

		// Act
		var first = await harness.RunAsync();
		harness.Time.Advance(TimeSpan.FromHours(1));
		var sameDay = await harness.RunAsync();
		harness.Time.Advance(TimeSpan.FromDays(1));
		harness.Garmin.Session.Daily = (_, _) => null;
		var healed = await harness.RunAsync();
		harness.Time.Advance(TimeSpan.FromHours(1));
		var short4 = await harness.RunAsync();

		// Assert
		first.Status.ShouldBe(SyncRunStatus.Partial);
		(await harness.ReadAsync($"SELECT window_from, window_to, resume_from FROM sync_runs WHERE id = {first.Id}")).ShouldBe([new DateOnly(2026, 11, 20), new DateOnly(2026, 12, 9), new DateOnly(2026, 11, 20)]);
		sameDay.Status.ShouldBe(SyncRunStatus.Partial);
		(await harness.ReadAsync($"SELECT window_from, resume_from FROM sync_runs WHERE id = {sameDay.Id}")).ShouldBe([new DateOnly(2026, 11, 20), new DateOnly(2026, 11, 20)]);
		healed.Status.ShouldBe(SyncRunStatus.Succeeded);
		(await harness.ReadAsync($"SELECT window_from, window_to, resume_from FROM sync_runs WHERE id = {healed.Id}")).ShouldBe([new DateOnly(2026, 11, 20), new DateOnly(2026, 12, 10), DBNull.Value]);
		(await harness.ReadAsync($"SELECT window_from, resume_from FROM sync_runs WHERE id = {short4.Id}")).ShouldBe([new DateOnly(2026, 12, 9), DBNull.Value]);
	}

	[Theory]
	[InlineData("steps", GarminFetchFailure.Rejected)]
	[InlineData("steps", GarminFetchFailure.ServerError)]
	[InlineData("hrv", GarminFetchFailure.Rejected)]
	public async Task PartialRunWithEveryDayCoveredShouldMoveTheCursorAsync(string key, GarminFetchFailure failure)
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.Session.Daily = (k, _) => k == key ? new GarminFetchFailed<string>(failure, null) : null;

		// Act
		var first = await harness.RunAsync();
		harness.Time.Advance(TimeSpan.FromDays(1));
		var second = await harness.RunAsync();

		// Assert
		first.Status.ShouldBe(SyncRunStatus.Partial);
		(await harness.ReadAsync($"SELECT resume_from IS NULL FROM sync_runs WHERE id = {first.Id}"))[0].ShouldBe(true);
		(await harness.ReadAsync($"SELECT window_from FROM sync_runs WHERE id = {second.Id}"))[0].ShouldBe(new DateOnly(2026, 12, 4));
	}

	[Fact]
	public async Task ProjectedEndpointServerErrorOnTheOldestDayShouldHoldTheCursorAsync()
	{
		// Arrange: hrv answers 5xx on 2026-12-03, the first day of the window and the only one the next day's 7-day minimum leaves out.
		await using var harness = await SyncHarness.CreateAsync(postgres);
		var oldest = new DateOnly(2026, 12, 3);
		harness.Garmin.Session.Daily = (key, day) => key == "hrv" && day == oldest ? new GarminFetchFailed<string>(GarminFetchFailure.ServerError, null) : null;

		// Act
		var first = await harness.RunAsync();
		harness.Time.Advance(TimeSpan.FromDays(1));
		harness.Garmin.Session.Daily = (_, _) => null;
		var second = await harness.RunAsync();

		// Assert
		first.Status.ShouldBe(SyncRunStatus.Partial);
		(await harness.ReadAsync($"SELECT window_from, resume_from FROM sync_runs WHERE id = {first.Id}")).ShouldBe([oldest, oldest]);
		second.Status.ShouldBe(SyncRunStatus.Succeeded);
		(await harness.ReadAsync($"SELECT window_from, resume_from FROM sync_runs WHERE id = {second.Id}")).ShouldBe([oldest, DBNull.Value]);
		harness.Garmin.Session.Requests.Count(r => r == "daily hrv 2026-12-03").ShouldBe(2);
	}

	[Fact]
	public async Task ProjectedEndpointServerErrorInsideTheWeekShouldNotHoldTheCursorAsync()
	{
		// passes-at-base: locks that a projected endpoint's 5xx on a day the next day's 7-day minimum still covers never holds the cursor
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.Session.Daily = (key, day) => key == "hrv" && day > new DateOnly(2026, 12, 3) ? new GarminFetchFailed<string>(GarminFetchFailure.ServerError, null) : null;

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Partial);
		(await harness.ReadAsync($"SELECT resume_from IS NULL FROM sync_runs WHERE id = {run.Id}"))[0].ShouldBe(true);
	}

	[Fact]
	public async Task RetriedDayThatFailsAgainShouldBeGivenUpAsync()
	{
		// Arrange: the last success ended on 2026-11-20; hrv and sleep answer 5xx on 2026-11-25 and 2026-11-26, and 2026-11-26 keeps failing.
		await using var harness = await SyncHarness.CreateAsync(postgres);
		await SeedSuccessAsync(harness, "2026-11-20T18:00:00Z", new DateOnly(2026, 11, 20));
		var healed = new DateOnly(2026, 11, 25);
		var broken = new DateOnly(2026, 11, 26);
		harness.Garmin.Session.Daily = (key, day) => (key == "hrv" || key == "sleep") && (day == healed || day == broken) ? new GarminFetchFailed<string>(GarminFetchFailure.ServerError, null) : null;

		// Act
		var first = await harness.RunAsync();
		harness.Time.Advance(TimeSpan.FromHours(1));
		harness.Garmin.Session.Daily = (key, day) => (key == "hrv" || key == "sleep") && day == broken ? new GarminFetchFailed<string>(GarminFetchFailure.ServerError, null) : null;
		var second = await harness.RunAsync();
		harness.Time.Advance(TimeSpan.FromHours(1));
		var third = await harness.RunAsync();

		// Assert
		first.Status.ShouldBe(SyncRunStatus.Partial);
		(await harness.ReadAsync($"SELECT window_from, resume_from FROM sync_runs WHERE id = {first.Id}")).ShouldBe([new DateOnly(2026, 11, 20), healed]);
		second.Status.ShouldBe(SyncRunStatus.Partial);
		(await harness.ReadAsync($"SELECT window_from, resume_from FROM sync_runs WHERE id = {second.Id}")).ShouldBe([healed, DBNull.Value]);
		third.Status.ShouldBe(SyncRunStatus.Succeeded);
		(await harness.ReadAsync($"SELECT window_from, resume_from FROM sync_runs WHERE id = {third.Id}")).ShouldBe([new DateOnly(2026, 12, 8), DBNull.Value]);
		harness.Garmin.Session.Requests.Count(r => r == "daily hrv 2026-11-25").ShouldBe(2);
		harness.Garmin.Session.Requests.Count(r => r == "daily hrv 2026-11-26").ShouldBe(2);
	}

	[Fact]
	public async Task TheResumeDayItselfFailingAgainShouldBeGivenUpAsync()
	{
		// passes-at-base: additive coverage of the day >= resumedFrom branch, which the window cleanup must keep
		// Arrange: the last success ended on 2026-11-20; hrv and sleep answer 5xx on 2026-11-25 in both runs, so the resume point itself fails again.
		await using var harness = await SyncHarness.CreateAsync(postgres);
		await SeedSuccessAsync(harness, "2026-11-20T18:00:00Z", new DateOnly(2026, 11, 20));
		var broken = new DateOnly(2026, 11, 25);
		harness.Garmin.Session.Daily = (key, day) => (key == "hrv" || key == "sleep") && day == broken ? new GarminFetchFailed<string>(GarminFetchFailure.ServerError, null) : null;

		// Act
		var first = await harness.RunAsync();
		harness.Time.Advance(TimeSpan.FromHours(1));
		var second = await harness.RunAsync();

		// Assert
		first.Status.ShouldBe(SyncRunStatus.Partial);
		(await harness.ReadAsync($"SELECT window_from, resume_from FROM sync_runs WHERE id = {first.Id}")).ShouldBe([new DateOnly(2026, 11, 20), broken]);
		second.Status.ShouldBe(SyncRunStatus.Partial);
		(await harness.ReadAsync($"SELECT window_from, resume_from FROM sync_runs WHERE id = {second.Id}")).ShouldBe([broken, DBNull.Value]);
	}

	[Fact]
	public async Task FailedStepsShouldBeStoredWithEndpointDayKindAndStatusAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		var serverError = new StepResult("api-get", StepOutcome.Unexpected, 503, BodyKind.Json, null, null, null, 5, null);
		var transport = new StepResult("api-get", StepOutcome.Unexpected, 0, BodyKind.Other, null, null, null, 30000, null);
		var notFound = new StepResult("api-get", StepOutcome.Rejected, 404, BodyKind.Json, null, null, null, 5, null);
		harness.Garmin.Session.Daily = (key, day) => (key, day.Day) switch
		{
			("sleep", 9) => new GarminFetchFailed<string>(GarminFetchFailure.ServerError, serverError),
			("steps", 8) => new GarminFetchFailed<string>(GarminFetchFailure.Transport, transport),
			("hrv", 7) => new GarminFetched<string>("not json"),
			_ => null,
		};
		harness.Garmin.Session.Profile = kind => kind == "gear" ? new GarminFetchFailed<string>(GarminFetchFailure.Rejected, notFound) : null;
		const string expected = """[{"endpoint":"sleep","day":"2026-12-09","kind":"ServerError","status":503},{"endpoint":"steps","day":"2026-12-08","kind":"Transport","status":null},{"endpoint":"hrv","day":"2026-12-07","kind":"Unparseable","status":null},{"endpoint":"profile gear","day":null,"kind":"Rejected","status":404}]""";

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Partial);
		run.Error.ShouldBe("4 failures; first: ServerError at sleep 2026-12-09");
		var row = await harness.ReadAsync($"SELECT failed_steps::text, failures FROM sync_runs WHERE id = {run.Id}");
		JsonNode.DeepEquals(JsonNode.Parse((string)row[0]), JsonNode.Parse(expected)).ShouldBeTrue();
		row[1].ShouldBe(4);
		run.FailedSteps.Count.ShouldBe(4);
	}

	[Fact]
	public async Task FailedStepsShouldStopAtTwoHundredAsync()
	{
		// Arrange: the last success ended on 2026-11-20, so the window is 20 days and 20 rejected endpoints a day fail 400 times.
		await using var harness = await SyncHarness.CreateAsync(postgres);
		await SeedSuccessAsync(harness, "2026-11-20T18:00:00Z", new DateOnly(2026, 11, 20));
		harness.Garmin.Session.Daily = (_, _) => new GarminFetchFailed<string>(GarminFetchFailure.Rejected, null);

		// Act
		var run = await harness.RunAsync();

		// Assert
		(await harness.ReadAsync($"SELECT failures, jsonb_array_length(failed_steps), failed_steps->0->>'endpoint', failed_steps->0->>'day', failed_steps->199->>'endpoint', failed_steps->199->>'day' FROM sync_runs WHERE id = {run.Id}")).ShouldBe([400, 200, "summary", "2026-12-09", "fitnessage", "2026-11-30"]);
		run.FailedSteps.Count.ShouldBe(200);
	}

	[Fact]
	public async Task DayWithOnlyNoDataAnswersShouldCountAsCoveredAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.Session.Daily = (key, _) => key == "hrv" ? new GarminNoData<string>() : new GarminFetchFailed<string>(GarminFetchFailure.Rejected, null);

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Partial);
		(await harness.ReadAsync($"SELECT resume_from IS NULL FROM sync_runs WHERE id = {run.Id}"))[0].ShouldBe(true);
	}

	[Fact]
	public async Task DayWithOnlyEmptyAnswersShouldCountAsCoveredAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.Session.Daily = (key, _) => key == "hrv" ? new GarminFetched<string>("{}") : new GarminFetchFailed<string>(GarminFetchFailure.Rejected, null);

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Partial);
		(await harness.ReadAsync($"SELECT resume_from IS NULL FROM sync_runs WHERE id = {run.Id}"))[0].ShouldBe(true);
	}

	[Fact]
	public async Task DayWithOnlyUnparseableAnswersShouldNotCountAsCoveredAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.Session.Daily = (_, day) => day == new DateOnly(2026, 12, 3) ? new GarminFetched<string>("<not json") : day == new DateOnly(2026, 12, 6) ? new GarminFetchFailed<string>(GarminFetchFailure.Unexpected, null) : null;

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Partial);
		(await harness.ReadAsync($"SELECT resume_from FROM sync_runs WHERE id = {run.Id}"))[0].ShouldBe(new DateOnly(2026, 12, 3));
	}

	[Fact]
	public async Task FailedAndSkippedRunsShouldLeaveResumeFromEmptyAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.Session.Daily = (_, _) => new GarminFetchFailed<string>(GarminFetchFailure.ServerError, null);
		var failed = await harness.RunAsync();
		harness.Garmin.OpenResult = new GarminConnectDenied(GarminAuthStatus.Expired);
		harness.Time.Advance(TimeSpan.FromHours(1));
		var skipped = await harness.RunAsync();

		// Act
		var rows = await harness.ReadAllAsync("SELECT status, resume_from IS NULL FROM sync_runs ORDER BY id");

		// Assert
		failed.Status.ShouldBe(SyncRunStatus.Failed);
		skipped.Status.ShouldBe(SyncRunStatus.Skipped);
		rows.ShouldBe([["failed", true], ["skipped", true]]);
	}

	[Theory]
	[InlineData("RateLimited")]
	[InlineData("Blocked")]
	[InlineData("Outage")]
	public async Task RefreshRateLimitAtOpenShouldCoolDownAsync(string reason)
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.OpenResult = new GarminConnectUnavailable(reason);
		var first = await harness.RunAsync();
		harness.Time.Advance(TimeSpan.FromMinutes(1));

		// Act
		var second = await harness.Sync.StartAsync(SyncTrigger.Manual, TestContext.Current.CancellationToken);
		harness.Time.Advance(TimeSpan.FromMinutes(30));
		harness.Garmin.OpenResult = null;
		var later = await harness.RunAsync();

		// Assert
		first.Status.ShouldBe(SyncRunStatus.Failed);
		first.Error.ShouldBe($"{reason} at refresh");
		var skipped = second.ShouldBeOfType<SyncSkipped>().Run;
		skipped.Status.ShouldBe(SyncRunStatus.Skipped);
		skipped.Error.ShouldBe("CoolingDown");
		harness.Garmin.OpenCalls.ShouldBe(2);
		later.Status.ShouldBe(SyncRunStatus.Succeeded);
	}

	[Theory]
	[InlineData("RateLimited")]
	[InlineData("Blocked")]
	[InlineData("Outage")]
	public async Task RefreshBlockAtOpenAfterAnUnauthorizedProfileShouldCoolDownAsync(string reason)
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.OpenResult = new GarminConnectFailed(GarminFetchFailure.Unauthorized, null, new GarminAccessUnavailable(reason));
		var first = await harness.RunAsync();
		harness.Time.Advance(TimeSpan.FromMinutes(1));

		// Act
		var second = await harness.Sync.StartAsync(SyncTrigger.Manual, TestContext.Current.CancellationToken);

		// Assert
		first.Status.ShouldBe(SyncRunStatus.Failed);
		first.Error.ShouldBe($"{reason} at refresh");
		var skipped = second.ShouldBeOfType<SyncSkipped>().Run;
		skipped.Error.ShouldBe("CoolingDown");
		harness.Garmin.OpenCalls.ShouldBe(1);
	}

	[Fact]
	public async Task RefreshUnavailableForAnotherReasonAtOpenShouldStayUnauthorizedAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.OpenResult = new GarminConnectFailed(GarminFetchFailure.Unauthorized, null, new GarminAccessUnavailable("TokenRefreshTransient"));

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Failed);
		run.Error.ShouldBe("Unauthorized at open");
	}

	[Theory]
	[InlineData("RateLimited")]
	[InlineData("Blocked")]
	[InlineData("Outage")]
	public async Task RefreshBlockMidRunShouldCoolDownAsync(string reason)
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.Session.RefreshOnUnauthorized = new GarminAccessUnavailable(reason);
		harness.Garmin.Session.Daily = (key, day) => key == "hrv" && day == new DateOnly(2026, 12, 9) ? new GarminFetchFailed<string>(GarminFetchFailure.Unauthorized, null) : null;
		var first = await harness.RunAsync();
		var requests = harness.Garmin.Session.Requests.Count;
		harness.Time.Advance(TimeSpan.FromMinutes(1));

		// Act
		var second = await harness.Sync.StartAsync(SyncTrigger.Manual, TestContext.Current.CancellationToken);

		// Assert
		first.Status.ShouldBe(SyncRunStatus.Failed);
		first.Error.ShouldBe($"{reason} at refresh");
		harness.Garmin.Session.Requests[requests - 1].ShouldBe(HrvToday);
		var skipped = second.ShouldBeOfType<SyncSkipped>().Run;
		skipped.Error.ShouldBe("CoolingDown");
		harness.Garmin.OpenCalls.ShouldBe(1);
		harness.Garmin.Session.Requests.Count.ShouldBe(requests);
	}

	[Fact]
	public async Task RefreshStopMidRunShouldBeListedInTheFailedStepsAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.Session.RefreshOnUnauthorized = new GarminAccessUnavailable("RateLimited");
		harness.Garmin.Session.Daily = (key, day) => key == "hrv" && day == new DateOnly(2026, 12, 9) ? new GarminFetchFailed<string>(GarminFetchFailure.Unauthorized, null) : null;

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Failed);
		run.Error.ShouldBe("RateLimited at refresh");
		var steps = JsonNode.Parse((string)(await harness.ReadAsync($"SELECT failed_steps::text FROM sync_runs WHERE id = {run.Id}"))[0])!;
		JsonNode.DeepEquals(steps, JsonNode.Parse("""[{"endpoint":"hrv","day":"2026-12-09","kind":"Unauthorized","status":null},{"endpoint":"refresh","day":null,"kind":"RateLimited","status":null}]""")).ShouldBeTrue();
		run.FailedSteps.Count.ShouldBe(2);
	}

	[Fact]
	public async Task RefreshUnavailableForAnotherReasonShouldNotCoolDownAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.Session.RefreshOnUnauthorized = new GarminAccessUnavailable("TokenRefreshTransient");
		harness.Garmin.Session.Daily = (key, day) => key == "hrv" && day == new DateOnly(2026, 12, 9) ? new GarminFetchFailed<string>(GarminFetchFailure.Unauthorized, null) : null;
		var first = await harness.RunAsync();
		harness.Time.Advance(TimeSpan.FromMinutes(1));
		harness.Garmin.Session.Stopped = null;
		harness.Garmin.Session.Daily = (_, _) => null;

		// Act
		var second = await harness.RunAsync();

		// Assert
		first.Error.ShouldBe("Unauthorized at hrv 2026-12-09");
		second.Status.ShouldBe(SyncRunStatus.Succeeded);
		harness.Garmin.OpenCalls.ShouldBe(2);
	}

	[Fact]
	public async Task SecondStartShouldReturnTheRunningRunAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		var release = new TaskCompletionSource();
		harness.Garmin.BeforeOpen = async token => await release.Task.WaitAsync(token);

		// Act
		var first = await harness.Sync.StartAsync(SyncTrigger.Manual, TestContext.Current.CancellationToken);
		var second = await harness.Sync.StartAsync(SyncTrigger.Schedule, TestContext.Current.CancellationToken);
		var rowsWhileRunning = await harness.CountAsync("SELECT count(*) FROM sync_runs");
		release.SetResult();
		var started = first.ShouldBeOfType<SyncStarted>();
		var finished = await started.Completion.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);

		// Assert
		started.Run.Status.ShouldBe(SyncRunStatus.Running);
		second.ShouldBeOfType<SyncAlreadyRunning>().Run.Id.ShouldBe(started.Run.Id);
		rowsWhileRunning.ShouldBe(1);
		finished.Status.ShouldBe(SyncRunStatus.Succeeded);
		var third = (await harness.Sync.StartAsync(SyncTrigger.Manual, TestContext.Current.CancellationToken)).ShouldBeOfType<SyncStarted>();
		(await third.Completion.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken)).Status.ShouldBe(SyncRunStatus.Succeeded);
	}

	[Fact]
	public async Task AbandonedRunningRowShouldFailAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		await harness.ExecuteAsync("INSERT INTO sync_runs (trigger, status, started_at) VALUES ('manual', 'running', '2026-12-08T10:00:00Z')");

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Succeeded);
		(await harness.ReadAllAsync("SELECT status, error, finished_at IS NOT NULL FROM sync_runs ORDER BY id")).ShouldBe([["failed", "Abandoned", true], ["succeeded", DBNull.Value, true]]);
	}

	[Fact]
	public async Task ShutdownShouldRecordCancelledAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		var reached = new TaskCompletionSource();
		harness.Garmin.Session.BeforeRequest = async (request, token) =>
		{
			if (request == HrvToday)
			{
				reached.SetResult();
				await Task.Delay(Timeout.Infinite, token);
			}
		};
		var start = await harness.Sync.StartAsync(SyncTrigger.Manual, TestContext.Current.CancellationToken);
		await reached.Task.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);

		// Act
		harness.Services.GetRequiredService<IHostApplicationLifetime>().StopApplication();
		var run = await start.ShouldBeOfType<SyncStarted>().Completion.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Failed);
		run.Error.ShouldBe("Cancelled");
		(await harness.CountAsync("SELECT count(*) FROM daily_wellness WHERE date = '2026-12-09'")).ShouldBe(1);
		(await harness.CountAsync("SELECT count(*) FROM garmin_daily_raw WHERE date = '2026-12-09' AND endpoint = 'summary'")).ShouldBe(1);
	}

	[Fact]
	public async Task PacingShouldWaitBetweenRequestsAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres, requestDelay: "00:00:01");
		var second = new TaskCompletionSource();
		harness.Garmin.Session.BeforeRequest = (request, _) =>
		{
			if (request == "activities 0")
			{
				second.SetResult();
			}

			return Task.CompletedTask;
		};
		var start = await harness.Sync.StartAsync(SyncTrigger.Manual, TestContext.Current.CancellationToken);

		// Act
		await Task.Delay(TimeSpan.FromMilliseconds(300), TestContext.Current.CancellationToken);
		var beforeAdvance = harness.Garmin.Session.Requests;
		harness.Time.Advance(TimeSpan.FromSeconds(1));
		await second.Task.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);

		// Assert
		beforeAdvance.ShouldBe(["open"]);
		harness.Garmin.Session.Requests.Take(2).ShouldBe(["open", "activities 0"]);
		harness.Services.GetRequiredService<IHostApplicationLifetime>().StopApplication();
		(await start.ShouldBeOfType<SyncStarted>().Completion.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken)).Error.ShouldBe("Cancelled");
	}

	[Fact]
	public async Task NoBodyOrSecretShouldReachLogsOrSyncRunsAsync()
	{
		// Arrange
		const string bodySentinel = "SENTINEL-BODY-7f3a";
		const string nameSentinel = "SENTINEL-NAME-91bc";
		const string exceptionSentinel = "SENTINEL-EXCEPTION-4d2e";
		const string titleSentinel = "SENTINEL-TITLE-c05a";
		await using var harness = await SyncHarness.CreateAsync(postgres, configure: services =>
		{
			services.RemoveAll<IActivityFitBlobStore>();
			services.AddSingleton<IActivityFitBlobStore>(new ThrowingBlobStore(exceptionSentinel));
		});
		await harness.ExecuteAsync("INSERT INTO garmin_activity_raw VALUES (90000000011, '{}'::jsonb, NULL, '2026-12-04 14:03:36', '2026-12-08T00:00:00Z', 'archive')");
		harness.Garmin.Session.Activities.AddRange([SyncHarness.Meta(90000000012, "2026-12-05 08:00:00", "new"), SyncHarness.Meta(StrengthId, "2026-12-04 14:03:36", nameSentinel)]);
		var failedStep = new StepResult("api-get", StepOutcome.Unexpected, 502, BodyKind.Html, "BAD_GATEWAY", "srv", null, 5, titleSentinel);
		harness.Garmin.Session.Daily = (key, day) => key switch
		{
			"steps" when day == new DateOnly(2026, 12, 9) => new GarminFetched<string>($$"""{"note": "{{bodySentinel}}"}"""),
			"sleep" when day == new DateOnly(2026, 12, 9) => new GarminFetchFailed<string>(GarminFetchFailure.ServerError, failedStep),
			_ => null,
		};

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Partial);
		(await harness.ReadAsync("SELECT payload::text FROM garmin_daily_raw WHERE date = '2026-12-09' AND endpoint = 'steps'"))[0].ShouldBeOfType<string>().ShouldContain(bodySentinel);
		(await harness.ReadAsync($"SELECT meta::text FROM garmin_activity_raw WHERE activity_id = {StrengthId}"))[0].ShouldBeOfType<string>().ShouldContain(nameSentinel);
		var stored = (await harness.ReadAsync($"SELECT coalesce(error, ''), counts::text, failed_steps::text FROM sync_runs WHERE id = {run.Id}")).Cast<string>().ToList();
		var seen = harness.Logs.Lines.Concat(stored).Concat([run.Error ?? string.Empty]).ToList();
		foreach (var sentinel in new[] { bodySentinel, nameSentinel, exceptionSentinel, titleSentinel })
		{
			seen.ShouldNotContain(line => line.Contains(sentinel, StringComparison.Ordinal), sentinel);
		}

		harness.Logs.Lines.ShouldContain(line => line.StartsWith("Information Autonomics.Sync", StringComparison.Ordinal));
		harness.Logs.Lines.Count(line => line.StartsWith("Warning Autonomics.Sync", StringComparison.Ordinal)).ShouldBe(2);
		harness.Logs.Lines.ShouldContain(line => line.Contains("sleep 2026-12-09", StringComparison.Ordinal) && line.Contains("502", StringComparison.Ordinal));
	}

	[Fact]
	public async Task ProjectionFailureShouldFailTheRunAndKeepTheRawRowsAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres, configure: services =>
		{
			services.RemoveAll<ReprocessService>();
			services.AddSingleton(sp => new ReprocessService(sp.GetRequiredService<IDbContextFactory<AutonomicsDbContext>>(), sp.GetRequiredService<TimeProvider>(), [new ThrowingProjection()]));
		});

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Failed);
		run.Error.ShouldBe("ProjectionFailed");
		(await harness.CountAsync("SELECT count(*) FROM garmin_daily_raw WHERE source = 'sync'")).ShouldBe(7 * GarminDailyEndpoints.All.Count);
		harness.Logs.Lines.ShouldContain(line => line.StartsWith("Warning Autonomics.Sync", StringComparison.Ordinal) && line.Contains("InvalidOperationException", StringComparison.Ordinal));
		harness.Logs.Lines.ShouldNotContain(line => line.Contains("projection-secret", StringComparison.Ordinal));
	}

	[Fact]
	public async Task ExceptionShouldRecordOnlyItsTypeNameAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.Session.BeforeRequest = (request, _) => request == HrvToday ? throw new InvalidOperationException("exception-secret") : Task.CompletedTask;

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Failed);
		run.Error.ShouldBe("InvalidOperationException");
		harness.Logs.Lines.ShouldNotContain(line => line.Contains("exception-secret", StringComparison.Ordinal));
	}

	[Fact]
	public async Task ExistingBlobShouldBeReusedWithoutADownloadAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		await harness.SeedKnownActivityAsync(StrengthId);
		var sha = await harness.Services.GetRequiredService<IActivityFitBlobStore>().AddAsync(90000000012, await File.ReadAllBytesAsync(GarminSamples.Path($"{RunId}.zip"), TestContext.Current.CancellationToken), TestContext.Current.CancellationToken);
		var known = new GarminActivityMeta(StrengthId, await File.ReadAllTextAsync(GarminSamples.Path($"{StrengthId}_meta.json"), TestContext.Current.CancellationToken));
		harness.Garmin.Session.Activities.AddRange([SyncHarness.Meta(90000000012, "2026-12-05 08:00:00"), known]);

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Succeeded);
		run.ActivitiesAdded.ShouldBe(1);
		harness.Garmin.Session.Requests.ShouldNotContain(r => r.StartsWith("download ", StringComparison.Ordinal));
		(await harness.ReadAsync("SELECT fit_sha256 FROM garmin_activity_raw WHERE activity_id = 90000000012"))[0].ShouldBe(sha);
	}

	[Fact]
	public async Task FailedActivitiesPageShouldStoreNothingAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.Session.Activities.AddRange(Enumerable.Range(0, 100).Select(i => SyncHarness.Meta(91000000100 - i, "2026-12-07 08:00:00")));
		harness.Garmin.Session.Page = start => start == 100 ? new GarminFetchFailed<IReadOnlyList<GarminActivityMeta>>(GarminFetchFailure.ServerError, null) : null;

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Partial);
		run.Error.ShouldBe("1 failures; first: ServerError at activities page 100");
		run.ActivitiesAdded.ShouldBe(0);
		(await harness.CountAsync("SELECT count(*) FROM garmin_activity_raw")).ShouldBe(0);
		harness.Garmin.Session.Requests.ShouldNotContain(r => r.StartsWith("download ", StringComparison.Ordinal));
	}

	private static Task SeedSuccessAsync(SyncHarness harness, string startedAt, DateOnly windowTo) =>
		harness.ExecuteAsync($"INSERT INTO sync_runs (trigger, status, started_at, finished_at, auth_status, window_from, window_to) VALUES ('schedule', 'succeeded', '{startedAt}', '{startedAt}', 'Connected', '{windowTo.AddDays(-6):yyyy-MM-dd}', '{windowTo:yyyy-MM-dd}')");

	private sealed class ThrowingBlobStore(string message = "blob store is down") : IActivityFitBlobStore
	{
		public Task<string?> GetSha256Async(long activityId, CancellationToken cancellationToken) => Task.FromResult<string?>(null);

		public Task<string> AddAsync(long activityId, byte[] zipBytes, CancellationToken cancellationToken) => throw new InvalidOperationException(message);
	}

	private sealed class ThrowingProjection : IProjection
	{
		public ReprocessScope Scope => ReprocessScope.Daily;

		public Task<int> ReprocessAsync(AutonomicsDbContext context, DateOnly? fromDate, DateOnly? toDate, DateTimeOffset projectedAt, CancellationToken cancellationToken) => throw new InvalidOperationException("projection-secret");
	}
}
