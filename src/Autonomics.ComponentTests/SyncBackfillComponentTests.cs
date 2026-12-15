using Autonomics.Garmin.Connect;
using Autonomics.Models;
using Autonomics.Sync;
using Autonomics.Testing;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

/// <summary>
/// The history backfill end to end: the real app over real Postgres and the scripted fake Garmin session, as <see cref="SyncComponentTests"/>.
/// Every run fetches the next 30 days of older history below the oldest fetched day (docs/architecture/GARMIN.md section 4, Backfill).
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
		var run = await RunBackfillAsync(harness, new DateOnly(2026, 1, 1));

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
	public async Task SecondBackfillShouldContinueBelowTheFirstUntilFromAsync()
	{
		// Arrange
		await using var harness = await SyncHarness.CreateAsync(postgres);

		// Act
		var first = await RunBackfillAsync(harness, new DateOnly(2026, 10, 20));
		var second = await RunBackfillAsync(harness, new DateOnly(2026, 10, 20));
		var third = await harness.Sync.StartBackfillAsync(new DateOnly(2026, 10, 20), TestContext.Current.CancellationToken);

		// Assert
		first.Status.ShouldBe(SyncRunStatus.Succeeded);
		second.Status.ShouldBe(SyncRunStatus.Succeeded);
		(await harness.ReadAsync($"SELECT window_from, window_to FROM sync_runs WHERE id = {second.Id}")).ShouldBe([new DateOnly(2026, 10, 20), new DateOnly(2026, 11, 5)]);
		var refused = third.ShouldBeOfType<SyncBackfillRefused>();
		refused.Reason.ShouldBe("Nothing older to fetch: the history already reaches 2026-10-20.");
		(await harness.CountAsync("SELECT count(*) FROM sync_runs")).ShouldBe(2);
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
		await harness.SeedKnownActivityAsync(StrengthId);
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
		var second = await RunBackfillAsync(harness, new DateOnly(2026, 10, 1));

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
		var second = await RunBackfillAsync(harness, new DateOnly(2026, 1, 1));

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
		var second = await RunBackfillAsync(harness, new DateOnly(2026, 1, 1));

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

	private static async Task<SyncRunDto> RunBackfillAsync(SyncHarness harness, DateOnly from)
	{
		var start = await harness.Sync.StartBackfillAsync(from, TestContext.Current.CancellationToken);
		var started = start.ShouldBeOfType<SyncStarted>();
		return await started.Completion.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);
	}
}
