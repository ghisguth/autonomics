using System.Net;
using System.Text.Json.Nodes;

using Autonomics.Garmin;
using Autonomics.Garmin.Connect;
using Autonomics.Models;
using Autonomics.Sync;
using Autonomics.Testing;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Npgsql;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

/// <summary>
/// The history backfill end to end: the real app over real Postgres and the scripted fake Garmin session, as <see cref="SyncComponentTests"/>.
/// A backfill job walks every 30-day chunk below the oldest fetched day down to the requested day, <c>Sync:BackfillPause</c> apart
/// (docs/architecture/GARMIN.md section 4, Backfill), and a second backfill while the job lives answers 409 with the job's newest run:
/// the running chunk during a chunk, the newest finished run in a pause.
/// </summary>
public sealed class SyncBackfillComponentTests(PostgresFixture postgres)
{
	private const long StrengthId = 90000000011;

	[Fact]
	public async Task BackfillShouldWalkThirtyDaysBelowTheOldestStoredDayAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);

		// Act
		var run = await RunBackfillAsync(harness, new DateOnly(2026, 11, 6));

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Succeeded);
		run.Trigger.ShouldBe(SyncTrigger.Backfill);
		var daily = harness.Garmin.Session.Requests.Where(r => r.StartsWith("daily ", StringComparison.Ordinal)).ToList();
		daily.Count.ShouldBe(30 * GarminDailyEndpoints.All.Count);
		daily[0][^10..].ShouldBe("2026-12-05");
		daily[^1][^10..].ShouldBe("2026-11-06");
		harness.Garmin.Session.Requests.ShouldNotContain(r => r.StartsWith("profile ", StringComparison.Ordinal));
		(await harness.ReadAsync($"SELECT trigger, window_from, window_to, resume_from FROM sync_runs WHERE id = {run.Id}")).ShouldBe(["backfill", new DateOnly(2026, 11, 6), new DateOnly(2026, 12, 5), DBNull.Value]);
		(await harness.CountAsync("SELECT count(*) FROM daily_wellness WHERE date = '2026-11-06'")).ShouldBe(1);
	}

	[Fact]
	public async Task BackfillShouldChainEveryChunkDownToTheFromAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);

		// Act
		var run = await RunBackfillAsync(harness, new DateOnly(2026, 10, 20));

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Succeeded);
		var windows = await harness.ReadAllAsync("SELECT window_from, window_to FROM sync_runs ORDER BY id");
		windows.Count.ShouldBe(2);
		windows[0].ShouldBe([new DateOnly(2026, 11, 6), new DateOnly(2026, 12, 5)]);
		windows[1].ShouldBe([new DateOnly(2026, 10, 20), new DateOnly(2026, 11, 5)]);
		harness.Garmin.Session.Requests.Where(r => r.StartsWith("daily ", StringComparison.Ordinal)).Count().ShouldBe(47 * GarminDailyEndpoints.All.Count);
		var refused = (await harness.Sync.StartBackfillAsync(new DateOnly(2026, 10, 20), TestContext.Current.CancellationToken)).ShouldBeOfType<SyncBackfillRefused>();
		refused.Reason.ShouldBe("Nothing older to fetch: the history already reaches 2026-10-20.");
		(await harness.CountAsync("SELECT count(*) FROM sync_runs")).ShouldBe(2);
	}

	// passes-at-base: guards the new chain against walking on past a run that stored nothing
	[Fact]
	public async Task BackfillShouldStopWhenARunStoredNothingAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.Session.Daily = (_, _) => new GarminNoData<string>();

		// Act
		var run = await RunBackfillAsync(harness, new DateOnly(2026, 1, 1));

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Succeeded);
		run.DailyUpserts.ShouldBe(0);
		run.ActivitiesAdded.ShouldBe(0);
		(await harness.CountAsync("SELECT count(*) FROM sync_runs")).ShouldBe(1);
		harness.Garmin.Session.Requests.Where(r => r.StartsWith("daily ", StringComparison.Ordinal)).Count().ShouldBe(30 * GarminDailyEndpoints.All.Count);
	}

	[Fact]
	public async Task BackfillDuringAPauseShouldBe409WithTheNewestRunAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres, backfillPause: "00:10:00");
		var service = harness.Services.GetRequiredService<SyncService>();

		// Act
		var start = await harness.Sync.StartBackfillAsync(new DateOnly(2026, 9, 20), TestContext.Current.CancellationToken);
		var started = start.ShouldBeOfType<SyncStarted>();

		// The job is parked in its first pause: the 409 carries chunk 1's finished run.
		await WaitForStageAsync(service, 0, 1);
		var duringPause = await harness.Sync.StartBackfillAsync(new DateOnly(2026, 9, 20), TestContext.Current.CancellationToken);
		var already = duringPause.ShouldBeOfType<SyncAlreadyRunning>();
		harness.Time.Advance(TimeSpan.FromMinutes(11));

		// The second chunk ran and the job is parked again: the 409 now carries the second chunk's finished run.
		await WaitForStageAsync(service, 0, 2);
		var secondId = (long)(await harness.ReadAllAsync("SELECT id FROM sync_runs ORDER BY id"))[1][0];
		var second = (await harness.Sync.StartBackfillAsync(new DateOnly(2026, 9, 20), TestContext.Current.CancellationToken)).ShouldBeOfType<SyncAlreadyRunning>();
		await AdvanceUntilDoneAsync(harness, started.Completion);
		var finished = await started.Completion.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);

		// Assert
		already.Run.Id.ShouldBe(started.Run.Id);
		already.Run.Status.ShouldBe(SyncRunStatus.Succeeded);
		second.Run.Id.ShouldBe(secondId);
		second.Run.Status.ShouldBe(SyncRunStatus.Succeeded);
		finished.Status.ShouldBe(SyncRunStatus.Succeeded);
		var windows = await harness.ReadAllAsync("SELECT window_from, window_to FROM sync_runs ORDER BY id");
		windows.Count.ShouldBe(3);
		windows[0].ShouldBe([new DateOnly(2026, 11, 6), new DateOnly(2026, 12, 5)]);
		windows[1].ShouldBe([new DateOnly(2026, 10, 7), new DateOnly(2026, 11, 5)]);
		windows[2].ShouldBe([new DateOnly(2026, 9, 20), new DateOnly(2026, 10, 6)]);
	}

	[Fact]
	public async Task BackfillDuringChunkTwoShouldBe409WithTheRunningChunkAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres, backfillPause: "00:10:00");
		var service = harness.Services.GetRequiredService<SyncService>();

		// Act
		var start = await harness.Sync.StartBackfillAsync(new DateOnly(2026, 9, 20), TestContext.Current.CancellationToken);
		var started = start.ShouldBeOfType<SyncStarted>();

		// The job is parked in its first pause; from there the hold keeps every request of chunk 2 until the test releases it.
		await WaitForStageAsync(service, 0, 1);
		var released = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		harness.Garmin.Session.BeforeRequest = async (_, token) => await released.Task.WaitAsync(TimeSpan.FromSeconds(60), token);
		harness.Time.Advance(TimeSpan.FromMinutes(11));

		// Chunk 2 has started and holds at its first request: the 409 must name it, running, not chunk 1's finished run.
		await WaitForStageAsync(service, 2, 1);
		var secondId = (long)(await harness.ReadAllAsync("SELECT id FROM sync_runs ORDER BY id"))[1][0];
		var duringChunk = await harness.Sync.StartBackfillAsync(new DateOnly(2026, 9, 20), TestContext.Current.CancellationToken);
		var already = duringChunk.ShouldBeOfType<SyncAlreadyRunning>();
		released.TrySetResult();
		await AdvanceUntilDoneAsync(harness, started.Completion);
		var finished = await started.Completion.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);

		// Assert
		already.Run.Id.ShouldBe(secondId);
		already.Run.Trigger.ShouldBe(SyncTrigger.Backfill);
		already.Run.Status.ShouldBe(SyncRunStatus.Running);
		finished.Status.ShouldBe(SyncRunStatus.Succeeded);
		(await harness.CountAsync("SELECT count(*) FROM sync_runs")).ShouldBe(3);
	}

	// passes-at-base: locks the existing behaviour that no pause follows the last chunk and the gate releases after it
	[Fact]
	public async Task NoPauseShouldFollowTheLastChunkAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres, backfillPause: "00:10:00");
		var service = harness.Services.GetRequiredService<SyncService>();

		// Act: two chunks with one pause between; after chunk 2 the job ends with the clock unmoved, so no pause can follow it.
		var start = await harness.Sync.StartBackfillAsync(new DateOnly(2026, 10, 20), TestContext.Current.CancellationToken);
		var started = start.ShouldBeOfType<SyncStarted>();
		await WaitForStageAsync(service, 0, 1);
		harness.Time.Advance(TimeSpan.FromMinutes(11));
		await WaitForStageAsync(service, 2, 1);
		var finished = await started.Completion.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);

		// Assert
		finished.Status.ShouldBe(SyncRunStatus.Succeeded);
		(await harness.CountAsync("SELECT count(*) FROM sync_runs")).ShouldBe(2);
		(await harness.ReadAsync("SELECT window_from, window_to FROM sync_runs ORDER BY id DESC LIMIT 1")).ShouldBe([new DateOnly(2026, 10, 20), new DateOnly(2026, 11, 5)]);

		// The gate is released after the final chunk: a manual sync starts at once.
		var after = await harness.Sync.StartAsync(SyncTrigger.Manual, TestContext.Current.CancellationToken);
		after.ShouldBeOfType<SyncStarted>();
	}

	[Fact]
	public async Task AManualSyncDuringAPauseShouldRunNormallyAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres, backfillPause: "00:10:00");
		var service = harness.Services.GetRequiredService<SyncService>();
		var start = await harness.Sync.StartBackfillAsync(new DateOnly(2026, 10, 20), TestContext.Current.CancellationToken);
		var started = start.ShouldBeOfType<SyncStarted>();

		// Act: the job is parked in its pause with its gate released, so the manual route starts and finishes a normal run during it.
		await WaitForStageAsync(service, 0, 1);
		using var client = harness.CreateClient();
		using var content = new StringContent(string.Empty, System.Text.Encoding.UTF8, "application/json");
		using var response = await client.PostAsync(new Uri("/autonomics/api/sync/garmin", UriKind.Relative), content, TestContext.Current.CancellationToken);
		response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
		var json = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!.AsObject();
		var manualId = json["id"]!.GetValue<long>();
		var manual = await WaitForStatusAsync(harness, manualId);

		// Assert
		json["status"]!.GetValue<string>().ShouldBe("running");
		json["trigger"]!.GetValue<string>().ShouldBe("manual");
		manual.ShouldBe("succeeded");
		(await harness.ReadAsync($"SELECT window_from, window_to FROM sync_runs WHERE id = {manualId}")).ShouldBe([new DateOnly(2026, 12, 3), new DateOnly(2026, 12, 9)]);
		await AdvanceUntilDoneAsync(harness, started.Completion);
		var finished = await started.Completion.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);
		finished.Status.ShouldBe(SyncRunStatus.Succeeded);
		(await harness.CountAsync("SELECT count(*) FROM sync_runs")).ShouldBe(3);
	}

	[Fact]
	public async Task BackfillPauseShouldShowNoRunningBackfillRowAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres, backfillPause: "00:10:00");
		var service = harness.Services.GetRequiredService<SyncService>();

		// Act
		var start = await harness.Sync.StartBackfillAsync(new DateOnly(2026, 10, 20), TestContext.Current.CancellationToken);
		var started = start.ShouldBeOfType<SyncStarted>();

		// The job is parked in its pause: watch the endpoint for the whole pause window.
		await WaitForStageAsync(service, 0, 1);
		using var client = harness.CreateClient();
		var runningSeen = false;
		for (var waited = TimeSpan.Zero; waited < TimeSpan.FromSeconds(1); waited += TimeSpan.FromMilliseconds(25))
		{
			using var response = await client.GetAsync(new Uri("/api/sync/runs", UriKind.Relative), TestContext.Current.CancellationToken);
			response.StatusCode.ShouldBe(HttpStatusCode.OK);
			var runs = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!.AsArray();
			runningSeen |= runs.Any(r => r!["trigger"]!.GetValue<string>() == "backfill" && r!["status"]!.GetValue<string>() == "running");
			await Task.Delay(25, TestContext.Current.CancellationToken);
		}

		// Assert
		runningSeen.ShouldBeFalse();
		(await harness.CountAsync("SELECT count(*) FROM sync_runs")).ShouldBe(1);
	}

	[Fact]
	public async Task ScheduledStopDuringThePauseShouldSkipTheNextChunkCoolingDownAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres, backfillPause: "00:10:00");
		var service = harness.Services.GetRequiredService<SyncService>();

		// Act
		var start = await harness.Sync.StartBackfillAsync(new DateOnly(2026, 10, 20), TestContext.Current.CancellationToken);
		var started = start.ShouldBeOfType<SyncStarted>();
		await WaitForStageAsync(service, 0, 1);

		// A scheduled run during the pause hits the scripted 429 and records the stop; the job's gate is released across the pause.
		harness.Garmin.Session.Daily = (key, _) => key == "hrv" ? new GarminFetchFailed<string>(GarminFetchFailure.RateLimited, null) : null;
		var scheduled = await RunDuringPauseAsync(harness, SyncTrigger.Schedule);
		scheduled.Status.ShouldBe(SyncRunStatus.Failed);
		var requestsAfterStop = harness.Garmin.Session.Requests.Count;

		await AdvanceUntilDoneAsync(harness, started.Completion);
		var finished = await started.Completion.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);

		// Assert
		finished.Status.ShouldBe(SyncRunStatus.Skipped);
		(await harness.ReadAsync("SELECT trigger, status, error FROM sync_runs ORDER BY id DESC LIMIT 1")).ShouldBe(["backfill", "skipped", "CoolingDown"]);
		harness.Garmin.Session.Requests.Count.ShouldBe(requestsAfterStop);
	}

	[Fact]
	public async Task SecondBackfillDuringThePauseAfterAScheduledRunShouldNameTheBackfillRunAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres, backfillPause: "00:10:00");
		var service = harness.Services.GetRequiredService<SyncService>();

		// Act
		var start = await harness.Sync.StartBackfillAsync(new DateOnly(2026, 10, 20), TestContext.Current.CancellationToken);
		var started = start.ShouldBeOfType<SyncStarted>();
		await WaitForStageAsync(service, 0, 1);

		// A scheduled run during the pause becomes the process's running run; the job's 409 must still name the backfill's newest run.
		var scheduled = await RunDuringPauseAsync(harness, SyncTrigger.Schedule);
		scheduled.Status.ShouldBe(SyncRunStatus.Succeeded);
		var duringPause = await harness.Sync.StartBackfillAsync(new DateOnly(2026, 10, 20), TestContext.Current.CancellationToken);
		var already = duringPause.ShouldBeOfType<SyncAlreadyRunning>();

		await AdvanceUntilDoneAsync(harness, started.Completion);
		var finished = await started.Completion.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);

		// Assert
		already.Run.Id.ShouldBe(started.Run.Id);
		already.Run.Trigger.ShouldBe(SyncTrigger.Backfill);
		finished.Status.ShouldBe(SyncRunStatus.Succeeded);
		(await harness.CountAsync("SELECT count(*) FROM sync_runs")).ShouldBe(3);
	}

	[Fact]
	public async Task BackfillShouldEndWithTheSkippedNextChunkAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres, backfillPause: "00:10:00");
		var service = harness.Services.GetRequiredService<SyncService>();
		var start = await harness.Sync.StartBackfillAsync(new DateOnly(2026, 10, 1), TestContext.Current.CancellationToken);
		var started = start.ShouldBeOfType<SyncStarted>();
		await WaitForStageAsync(service, 0, 1);

		// Act: the session expires while the job waits in its pause: the checks follow the pause, so the next chunk is skipped, never run.
		harness.Session.Status = GarminAuthStatus.Expired;
		await AdvanceUntilDoneAsync(harness, started.Completion);
		var finished = await started.Completion.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);

		// Assert
		finished.Status.ShouldBe(SyncRunStatus.Skipped);
		(await harness.ReadAllAsync("SELECT status, auth_status FROM sync_runs ORDER BY id")).ShouldBe([["succeeded", "Connected"], ["skipped", "Expired"]]);
	}

	[Fact]
	public async Task BackfillShouldNotMoveTheScheduledCursorAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);

		// Act
		await RunBackfillAsync(harness, new DateOnly(2026, 11, 1));
		var run = await harness.RunAsync();

		// Assert
		(await harness.ReadAsync($"SELECT window_from, window_to FROM sync_runs WHERE id = {run.Id}")).ShouldBe([new DateOnly(2026, 12, 3), new DateOnly(2026, 12, 9)]);
	}

	[Fact]
	public async Task BackfillShouldTakeOnlyUnknownActivitiesInsideTheWindowAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		await harness.SeedKnownActivityAsync(StrengthId, fileless: true);
		harness.Garmin.Session.Activities.Add(SyncHarness.Meta(90000000020, "2026-12-07 08:00:00"));
		harness.Garmin.Session.Activities.Add(new GarminActivityMeta(StrengthId, GarminSamples.Text($"{StrengthId}_meta.json")));
		harness.Garmin.Session.Activities.Add(SyncHarness.Meta(90000000021, "2026-11-20 08:00:00"));
		harness.Garmin.Session.Activities.Add(SyncHarness.Meta(90000000023, "2026-11-01 08:00:00"));
		harness.Garmin.Session.Activities.Add(SyncHarness.Meta(90000000024, "2026-10-01 08:00:00"));

		// Act
		var run = await RunBackfillAsync(harness, new DateOnly(2026, 11, 15));

		// Assert
		run.ActivitiesAdded.ShouldBe(1);
		(await harness.ReadAllAsync("SELECT activity_id FROM garmin_activity_raw ORDER BY activity_id")).Select(r => (long)r[0]).ShouldBe([StrengthId, 90000000021L]);
		harness.Garmin.Session.Requests.Where(r => r.StartsWith("download ", StringComparison.Ordinal)).ShouldBe(["download 90000000021"]);
		harness.Garmin.Session.Requests.Where(r => r.StartsWith("activities ", StringComparison.Ordinal)).ShouldBe(["activities 0"]);
	}

	[Fact]
	public async Task BackfillShouldGoOnAfterAFailedDownloadAndAFailedDayAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.Session.Activities.Add(SyncHarness.Meta(90000000031, "2026-11-25 08:00:00"));
		harness.Garmin.Session.Activities.Add(SyncHarness.Meta(90000000032, "2026-11-20 08:00:00"));
		harness.Garmin.Session.Activities.Add(SyncHarness.Meta(90000000033, "2026-11-10 08:00:00"));
		harness.Garmin.Session.Download = id => id == 90000000032 ? new GarminFetchFailed<byte[]>(GarminFetchFailure.Transport, null) : null;
		harness.Garmin.Session.Daily = (_, day) => day == new DateOnly(2026, 11, 20) ? new GarminFetchFailed<string>(GarminFetchFailure.Rejected, null) : null;

		// Act
		var first = await RunBackfillAsync(harness, new DateOnly(2026, 11, 6));
		var second = await RunBackfillAsync(harness, new DateOnly(2026, 10, 7));

		// Assert
		first.Status.ShouldBe(SyncRunStatus.Partial);
		first.ActivitiesAdded.ShouldBe(2);
		(await harness.ReadAllAsync("SELECT activity_id FROM garmin_activity_raw ORDER BY activity_id")).Select(r => (long)r[0]).ShouldBe([90000000031L, 90000000033L]);
		(await harness.ReadAsync($"SELECT resume_from FROM sync_runs WHERE id = {first.Id}"))[0].ShouldBe(DBNull.Value);
		(await harness.ReadAsync($"SELECT window_from, window_to FROM sync_runs WHERE id = {second.Id}")).ShouldBe([new DateOnly(2026, 10, 7), new DateOnly(2026, 11, 5)]);
	}

	[Fact]
	public async Task BackfillShouldStopOnAFailedActivityPageAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.Session.Page = start => start == 0 ? new GarminFetchFailed<IReadOnlyList<GarminActivityMeta>>(GarminFetchFailure.ServerError, null) : null;

		// Act
		var first = await RunBackfillAsync(harness, new DateOnly(2026, 1, 1));
		var requestsAfterStop = harness.Garmin.Session.Requests;
		harness.Garmin.Session.Page = _ => null;
		var second = await RunBackfillAsync(harness, new DateOnly(2026, 11, 6));

		// Assert
		first.Status.ShouldBe(SyncRunStatus.Failed);
		first.Error.ShouldBe("ServerError at activities page 0");
		requestsAfterStop.ShouldNotContain(r => r.StartsWith("daily ", StringComparison.Ordinal));
		var windows = await harness.ReadAllAsync("SELECT window_from, window_to FROM sync_runs ORDER BY id");
		windows.Count.ShouldBe(2);
		windows[1].ShouldBe(windows[0]);
	}

	[Fact]
	public async Task BackfillRateLimitShouldCoolDownEveryTriggerAndRetryTheWindowAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.Session.Daily = (key, day) => key == "hrv" && day == new DateOnly(2026, 12, 5) ? new GarminFetchFailed<string>(GarminFetchFailure.RateLimited, null) : null;

		// Act
		var first = await RunBackfillAsync(harness, new DateOnly(2026, 1, 1));
		var rowsAfterStop = await harness.CountAsync("SELECT count(*) FROM garmin_daily_raw WHERE date = '2026-12-05'");
		var skipped = await harness.Sync.StartAsync(SyncTrigger.Manual, TestContext.Current.CancellationToken);
		harness.Time.Advance(TimeSpan.FromMinutes(31));
		harness.Garmin.Session.Daily = (_, _) => null;
		harness.Garmin.Session.Stopped = null;
		var second = await RunBackfillAsync(harness, new DateOnly(2026, 11, 6));

		// Assert
		first.Status.ShouldBe(SyncRunStatus.Failed);
		first.Error.ShouldBe("RateLimited at hrv 2026-12-05");
		rowsAfterStop.ShouldBe(GarminDailyEndpoints.All.TakeWhile(e => e != "hrv").Count());
		var cooled = skipped.ShouldBeOfType<SyncSkipped>().Run;
		cooled.Status.ShouldBe(SyncRunStatus.Skipped);
		cooled.Error.ShouldBe("CoolingDown");
		(await harness.ReadAsync($"SELECT window_from, window_to FROM sync_runs WHERE id = {second.Id}")).ShouldBe([new DateOnly(2026, 11, 6), new DateOnly(2026, 12, 5)]);
	}

	[Fact]
	public async Task BackfillShouldRefuseAFromMoreThanFiveYearsBackAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);

		// Act
		var result = await harness.Sync.StartBackfillAsync(new DateOnly(2021, 12, 8), TestContext.Current.CancellationToken);

		// Assert
		var refused = result.ShouldBeOfType<SyncBackfillRefused>();
		refused.Reason.ShouldBe("A backfill reaches back at most 5 years, to 2021-12-09.");
		(await harness.CountAsync("SELECT count(*) FROM sync_runs")).ShouldBe(0);
		harness.Garmin.Session.Requests.ShouldBeEmpty();
	}

	[Fact]
	public async Task ShutdownShouldWaitForAChunkThatStartedAfterASyncDuringThePauseAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres, backfillPause: "00:10:00");
		var service = harness.Services.GetRequiredService<SyncService>();
		var start = await harness.Sync.StartBackfillAsync(new DateOnly(2026, 10, 20), TestContext.Current.CancellationToken);
		var started = start.ShouldBeOfType<SyncStarted>();
		await WaitForStageAsync(service, 0, 1);

		// A scheduled sync runs during the pause: it replaces the process's current run with its own finished task.
		var scheduled = await RunDuringPauseAsync(harness, SyncTrigger.Schedule);
		scheduled.Status.ShouldBe(SyncRunStatus.Succeeded);

		// The job leaves its pause and chunk 2 is held at its first request while the shutdown guard is called directly.
		harness.Garmin.Session.BeforeRequest = (_, token) => Task.Delay(Timeout.Infinite, token);
		harness.Time.Advance(TimeSpan.FromMinutes(11));
		await WaitForStageAsync(service, 2, 1);
		var shutdown = new SyncShutdownService(service);
		var guard = shutdown.StopAsync(TestContext.Current.CancellationToken);

		// Act: the guard must stay open while chunk 2 runs, and the stop ends the chunk at its request.
		guard.IsCompleted.ShouldBeFalse();
		harness.Services.GetRequiredService<IHostApplicationLifetime>().StopApplication();
		await guard.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);
		var finished = await started.Completion.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);

		// Assert
		finished.Status.ShouldBe(SyncRunStatus.Failed);
		finished.Error.ShouldBe("Cancelled");
		(await harness.ReadAllAsync("SELECT status, error FROM sync_runs ORDER BY id")).ShouldBe([["succeeded", DBNull.Value], ["succeeded", DBNull.Value], ["failed", "Cancelled"]]);
	}

	[Fact]
	public async Task AStopDuringThePauseShouldEndTheJobAtThePauseAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres, backfillPause: "00:10:00");
		var service = harness.Services.GetRequiredService<SyncService>();
		var start = await harness.Sync.StartBackfillAsync(new DateOnly(2026, 10, 20), TestContext.Current.CancellationToken);
		var started = start.ShouldBeOfType<SyncStarted>();

		// Act: the job's own pause signal proves it is suspended in its pause when the application stops; the job ends at the pause, never faulting on the cancelled token.
		await WaitForStageAsync(service, 0, 1);
		var requestsAfterChunk1 = harness.Garmin.Session.Requests.Count;
		harness.Services.GetRequiredService<IHostApplicationLifetime>().StopApplication();
		var finished = await started.Completion.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);

		// Assert
		finished.Status.ShouldBe(SyncRunStatus.Succeeded);
		finished.Id.ShouldBe(started.Run.Id);
		(await harness.CountAsync("SELECT count(*) FROM sync_runs")).ShouldBe(1);
		(await harness.ReadAllAsync("SELECT status, error FROM sync_runs ORDER BY id")).ShouldBe([["succeeded", DBNull.Value]]);
		harness.Garmin.Session.Requests.Count.ShouldBe(requestsAfterChunk1);
	}

	[Fact]
	public async Task AStopWhileAManualSyncHoldsTheGateAtThePauseEndShouldEndTheJobStoppedAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres, backfillPause: "00:10:00");
		var service = harness.Services.GetRequiredService<SyncService>();
		var start = await harness.Sync.StartBackfillAsync(new DateOnly(2026, 10, 20), TestContext.Current.CancellationToken);
		var started = start.ShouldBeOfType<SyncStarted>();
		await WaitForStageAsync(service, 0, 1);

		// Act: a manual sync takes the gate and holds at its first request; the pause ends under it, the job queues on the gate, and the application stops while the job waits.
		harness.Garmin.Session.BeforeRequest = (_, token) => Task.Delay(Timeout.Infinite, token);
		var manual = await harness.Sync.StartAsync(SyncTrigger.Manual, TestContext.Current.CancellationToken);
		manual.ShouldBeOfType<SyncStarted>();
		harness.Time.Advance(TimeSpan.FromMinutes(11));
		harness.Services.GetRequiredService<IHostApplicationLifetime>().StopApplication();
		var finished = await started.Completion.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);

		// Assert
		finished.Status.ShouldBe(SyncRunStatus.Succeeded);
		finished.Id.ShouldBe(started.Run.Id);
		started.Completion.IsFaulted.ShouldBeFalse();
		harness.Logs.Lines.ShouldNotContain(line => line.StartsWith("Error", StringComparison.Ordinal));
	}

	[Fact]
	public async Task AStoreFaultWhilePreparingTheNextChunkShouldBeLoggedAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres, backfillPause: "00:10:00");
		var service = harness.Services.GetRequiredService<SyncService>();
		var start = await harness.Sync.StartBackfillAsync(new DateOnly(2026, 10, 20), TestContext.Current.CancellationToken);
		var started = start.ShouldBeOfType<SyncStarted>();
		await WaitForStageAsync(service, 0, 1);

		// Act: the run store goes away while the job pauses; the next chunk's preparing writes to it and throws.
		await harness.ExecuteAsync("DROP TABLE sync_runs");
		harness.Time.Advance(TimeSpan.FromMinutes(11));
		await started.Completion.ShouldThrowAsync<PostgresException>();

		// Assert
		harness.Logs.Lines.ShouldContain(line => line.StartsWith("Error", StringComparison.Ordinal) && line.Contains("2026-10-20", StringComparison.Ordinal) && line.Contains("2026-11-05", StringComparison.Ordinal));
	}

	[Fact]
	public async Task FetchARetryDayOnceBeforeWalkingOnAsync()
	{
		// Arrange: hrv answers 5xx on 2026-12-01 in the chunk's first fetch; the retry chunk heals it and the job walks on.
		await using var harness = await SyncHarness.CreateAsync(postgres);
		var retryDay = new DateOnly(2026, 12, 1);
		var healed = false;
		harness.Garmin.Session.Daily = (key, day) =>
		{
			if (key == "hrv" && day == retryDay && !healed)
			{
				healed = true;
				return new GarminFetchFailed<string>(GarminFetchFailure.ServerError, null);
			}

			return null;
		};

		// Act
		var run = await RunBackfillAsync(harness, new DateOnly(2026, 11, 1));

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Succeeded);
		var windows = await harness.ReadAllAsync("SELECT window_from, window_to, status, resume_from FROM sync_runs ORDER BY id");
		windows.Count.ShouldBe(3);
		windows[0].ShouldBe([new DateOnly(2026, 11, 6), new DateOnly(2026, 12, 5), "partial", retryDay]);
		windows[1].ShouldBe([new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 5), "succeeded", DBNull.Value]);
		windows[2].ShouldBe([new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 5), "succeeded", DBNull.Value]);
		harness.Garmin.Session.Requests.Count(r => r == "daily hrv 2026-12-01").ShouldBe(2);
	}

	[Fact]
	public async Task GiveUpARetryDayThatFailsAgainAsync()
	{
		// Arrange: hrv answers 5xx on 2026-12-01 in the chunk and in its retry; the day is given up and the job walks on.
		await using var harness = await SyncHarness.CreateAsync(postgres);
		harness.Garmin.Session.Daily = (key, day) => key == "hrv" && day == new DateOnly(2026, 12, 1) ? new GarminFetchFailed<string>(GarminFetchFailure.ServerError, null) : null;

		// Act
		var run = await RunBackfillAsync(harness, new DateOnly(2026, 11, 1));

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Succeeded);
		var windows = await harness.ReadAllAsync("SELECT window_from, window_to, status, resume_from FROM sync_runs ORDER BY id");
		windows.Count.ShouldBe(3);
		windows[0].ShouldBe([new DateOnly(2026, 11, 6), new DateOnly(2026, 12, 5), "partial", new DateOnly(2026, 12, 1)]);
		windows[1].ShouldBe([new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 5), "partial", DBNull.Value]);
		windows[2].ShouldBe([new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 5), "succeeded", DBNull.Value]);
		harness.Garmin.Session.Requests.Count(r => r == "daily hrv 2026-12-01").ShouldBe(2);
	}

	[Fact]
	public async Task SkippedRetryChunkIsFetchedFirstByTheNextBackfillAsync()
	{
		// Arrange: hrv answers 5xx on 2026-12-01 in the chunk; the job's retry chunk is skipped CoolingDown, and the next backfill command fetches the stored resume range first.
		await using var harness = await SyncHarness.CreateAsync(postgres, backfillPause: "00:10:00");
		var service = harness.Services.GetRequiredService<SyncService>();
		static GarminFetch<string>? Hrv5xx(string key, DateOnly day) =>
			key == "hrv" && day == new DateOnly(2026, 12, 1) ? new GarminFetchFailed<string>(GarminFetchFailure.ServerError, null) : null;
		harness.Garmin.Session.Daily = Hrv5xx;

		// Act
		var start = await harness.Sync.StartBackfillAsync(new DateOnly(2026, 11, 1), TestContext.Current.CancellationToken);
		var started = start.ShouldBeOfType<SyncStarted>();
		await WaitForStageAsync(service, 0, 1);

		// A scheduled run during the pause hits the scripted 429 and cools every trigger: the job's retry chunk is skipped when it leaves the pause.
		harness.Garmin.Session.Daily = (key, _) => key == "hrv" ? new GarminFetchFailed<string>(GarminFetchFailure.RateLimited, null) : null;
		var scheduled = await RunDuringPauseAsync(harness, SyncTrigger.Schedule);
		scheduled.Status.ShouldBe(SyncRunStatus.Failed);
		await AdvanceUntilDoneAsync(harness, started.Completion);
		var finished = await started.Completion.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);
		finished.Status.ShouldBe(SyncRunStatus.Skipped);

		// The cool-down has passed: the next backfill command fetches the stored resume range first, then walks on.
		harness.Time.Advance(TimeSpan.FromMinutes(31));
		harness.Garmin.Session.Daily = Hrv5xx;
		harness.Garmin.Session.Stopped = null;
		var rerun = await RunPausingBackfillAsync(harness, new DateOnly(2026, 11, 1));

		// Assert
		rerun.Status.ShouldBe(SyncRunStatus.Succeeded);
		var windows = await harness.ReadAllAsync("SELECT window_from, window_to, status, resume_from FROM sync_runs ORDER BY id");
		windows.Count.ShouldBe(5);
		windows[0].ShouldBe([new DateOnly(2026, 11, 6), new DateOnly(2026, 12, 5), "partial", new DateOnly(2026, 12, 1)]);
		windows[1].ShouldBe([new DateOnly(2026, 12, 3), new DateOnly(2026, 12, 9), "failed", DBNull.Value]);
		windows[2].ShouldBe([DBNull.Value, DBNull.Value, "skipped", DBNull.Value]);
		windows[3].ShouldBe([new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 5), "partial", DBNull.Value]);
		windows[4].ShouldBe([new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 5), "succeeded", DBNull.Value]);
		harness.Garmin.Session.Requests.Count(r => r == "daily hrv 2026-12-01").ShouldBe(2);
	}

	[Fact]
	public async Task RestartedBackfillShouldFetchTheStoredResumeRangeFirstAsync()
	{
		// Arrange: hrv answers 5xx on 2026-12-01; the application stops during the job's first pause, before the retry chunk runs.
		await using var harness = await SyncHarness.CreateAsync(postgres, backfillPause: "00:10:00");
		var service = harness.Services.GetRequiredService<SyncService>();
		harness.Garmin.Session.Daily = (key, day) => key == "hrv" && day == new DateOnly(2026, 12, 1) ? new GarminFetchFailed<string>(GarminFetchFailure.ServerError, null) : null;
		var start = await harness.Sync.StartBackfillAsync(new DateOnly(2026, 11, 6), TestContext.Current.CancellationToken);
		var started = start.ShouldBeOfType<SyncStarted>();
		await WaitForStageAsync(service, 0, 1);

		// The application stops in the pause: the job ends with the chunk's partial row, the retry still to run.
		harness.Services.GetRequiredService<IHostApplicationLifetime>().StopApplication();
		var finished = await started.Completion.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);
		finished.Status.ShouldBe(SyncRunStatus.Partial);

		// Act: a second app over the same databases — a fresh clock and fakes, no re-seed — runs the same command.
		await using var restarted = await harness.RestartAsync();
		restarted.Garmin.Session.Daily = (key, day) => key == "hrv" && day == new DateOnly(2026, 12, 1) ? new GarminFetchFailed<string>(GarminFetchFailure.ServerError, null) : null;
		var rerun = await RunBackfillAsync(restarted, new DateOnly(2026, 11, 6));

		// Assert
		rerun.Status.ShouldBe(SyncRunStatus.Partial);
		var windows = await restarted.ReadAllAsync("SELECT window_from, window_to, status, resume_from FROM sync_runs ORDER BY id");
		windows.Count.ShouldBe(2);
		windows[0].ShouldBe([new DateOnly(2026, 11, 6), new DateOnly(2026, 12, 5), "partial", new DateOnly(2026, 12, 1)]);
		windows[1].ShouldBe([new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 5), "partial", DBNull.Value]);
		restarted.Garmin.Session.Requests.Count(r => r == "daily hrv 2026-12-01").ShouldBe(1);
	}

	[Fact]
	public async Task WalkedAfterARetryChunkShouldAlsoBeRetriedAsync()
	{
		// Arrange: hrv answers 5xx on 2026-12-01 (the first chunk) and on 2026-11-03 (the chunk walked after that retry); each chunk gets one retry.
		await using var harness = await SyncHarness.CreateAsync(postgres, backfillPause: "00:10:00");
		harness.Garmin.Session.Daily = (key, day) =>
			key == "hrv" && (day == new DateOnly(2026, 12, 1) || day == new DateOnly(2026, 11, 3))
				? new GarminFetchFailed<string>(GarminFetchFailure.ServerError, null)
				: null;

		// Act
		var run = await RunPausingBackfillAsync(harness, new DateOnly(2026, 11, 1));

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Partial);
		var windows = await harness.ReadAllAsync("SELECT window_from, window_to, status, resume_from FROM sync_runs ORDER BY id");
		windows.Count.ShouldBe(4);
		windows[0].ShouldBe([new DateOnly(2026, 11, 6), new DateOnly(2026, 12, 5), "partial", new DateOnly(2026, 12, 1)]);
		windows[1].ShouldBe([new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 5), "partial", DBNull.Value]);
		windows[2].ShouldBe([new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 5), "partial", new DateOnly(2026, 11, 3)]);
		windows[3].ShouldBe([new DateOnly(2026, 11, 3), new DateOnly(2026, 11, 5), "partial", DBNull.Value]);
		harness.Garmin.Session.Requests.Count(r => r == "daily hrv 2026-12-01").ShouldBe(2);
		harness.Garmin.Session.Requests.Count(r => r == "daily hrv 2026-11-03").ShouldBe(2);
	}

	// Waits for the job's stage signals with a cap: a stage that never arrives fails the test instead of hanging it.
	private static Task WaitForStageAsync(SyncService service, int chunkStarts, int pauses) =>
		service
			.WaitForBackfillAsync(chunkStarts, pauses, TestContext.Current.CancellationToken)
			.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);

	// Starts a run while the backfill job waits in its pause: the job's gate is released across the pause, so the start succeeds at once.
	private static async Task<SyncRunDto> RunDuringPauseAsync(SyncHarness harness, SyncTrigger trigger)
	{
		var start = await harness.Sync.StartAsync(trigger, TestContext.Current.CancellationToken);
		var started = start.ShouldBeOfType<SyncStarted>();
		return await started.Completion.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);
	}

	// Steps the fake clock once per pause entry: it waits for the job's own pause signal before advancing. A pause that
	// never arrives means the job ended without it, so the completion wait below ends the walk.
	private static async Task AdvanceUntilDoneAsync(SyncHarness harness, Task completion)
	{
		var service = harness.Services.GetRequiredService<SyncService>();
		var pauses = 0;
		while (!completion.IsCompleted)
		{
			pauses++;
			try
			{
				await service.WaitForBackfillAsync(0, pauses, TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
			}
			catch (TimeoutException)
			{
				await completion.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);
				return;
			}

			harness.Time.Advance(TimeSpan.FromMinutes(11));
		}
	}

	// Polls the run's row until it is no longer running: the fake clock does not move, so a job in its pause waits for the test to advance it.
	private static async Task<string> WaitForStatusAsync(SyncHarness harness, long runId)
	{
		for (var waited = TimeSpan.Zero; waited < TimeSpan.FromSeconds(6); waited += TimeSpan.FromMilliseconds(10))
		{
			var status = (string)(await harness.ReadAsync($"SELECT status FROM sync_runs WHERE id = {runId}"))[0];
			if (status != "running")
			{
				return status;
			}

			await Task.Delay(10, TestContext.Current.CancellationToken);
		}

		return "running";
	}

	private static async Task<SyncRunDto> RunBackfillAsync(SyncHarness harness, DateOnly from)
	{
		var start = await harness.Sync.StartBackfillAsync(from, TestContext.Current.CancellationToken);
		var started = start.ShouldBeOfType<SyncStarted>();
		return await started.Completion.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);
	}

	// Runs a backfill whose job pauses between its chunks, stepping the fake clock through every pause.
	private static async Task<SyncRunDto> RunPausingBackfillAsync(SyncHarness harness, DateOnly from)
	{
		var start = await harness.Sync.StartBackfillAsync(from, TestContext.Current.CancellationToken);
		var started = start.ShouldBeOfType<SyncStarted>();
		await AdvanceUntilDoneAsync(harness, started.Completion);
		return await started.Completion.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);
	}
}
