using System.Security.Cryptography;

using Autonomics.Models;
using Autonomics.Storage;
using Autonomics.Testing;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Npgsql;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

/// <summary>The sync's stores over real Postgres (the shared fixture) and the in-memory blob context the factory always swaps in.</summary>
public sealed class SyncStoresComponentTests(PostgresFixture postgres)
{
	private static readonly DateOnly Day = new(2026, 12, 6);

	private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));

	[Fact]
	public async Task UpsertDailyShouldReplaceAnArchiveRowAndBumpFetchedAtAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await ExecuteAsync(connection, "INSERT INTO garmin_daily_raw VALUES ('2026-12-06', 'steps', '{\"totalSteps\": 66}', '2026-12-07T00:00:00Z', 'archive')");
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		var store = factory.Services.GetRequiredService<IGarminRawStore>();

		// Act
		await store.UpsertDailyAsync(Day, "steps", """{"totalSteps": 9000,  "a": [1, 2]}""", TestContext.Current.CancellationToken);

		// Assert
		var row = await ReadAsync(connection, "SELECT payload->>'totalSteps', source, fetched_at FROM garmin_daily_raw WHERE date = '2026-12-06' AND endpoint = 'steps'");
		row[0].ShouldBe("9000");
		row[1].ShouldBe("sync");
		((DateTime)row[2]).ShouldBe(_time.GetUtcNow().UtcDateTime);
		(await store.GetNewestDailyDateAsync(TestContext.Current.CancellationToken)).ShouldBe(Day);
	}

	[Fact]
	public async Task UpsertProfileShouldStoreAnEmptyListAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		var store = factory.Services.GetRequiredService<IGarminRawStore>();

		// Act
		await store.UpsertProfileAsync("gear", "[]", TestContext.Current.CancellationToken);
		await store.UpsertProfileAsync("gear", "[]", TestContext.Current.CancellationToken);

		// Assert
		(await ReadAsync(connection, "SELECT payload::text, source FROM garmin_profile_raw WHERE kind = 'gear'")).ShouldBe(["[]", "sync"]);
	}

	[Fact]
	public async Task InsertActivityShouldNeverChangeAnExistingHashAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		var store = factory.Services.GetRequiredService<IGarminRawStore>();
		var start = new DateTime(2026, 12, 6, 7, 30, 0, DateTimeKind.Unspecified);
		var token = TestContext.Current.CancellationToken;

		// Act
		var first = await store.InsertActivityAsync(7, """{"a": 1}""", "aa", start, token);
		var second = await store.InsertActivityAsync(7, """{"a": 2}""", "bb", start, token);

		// Assert
		first.ShouldBeTrue();
		second.ShouldBeFalse();
		(await ReadAsync(connection, "SELECT fit_sha256, meta->>'a', source FROM garmin_activity_raw WHERE activity_id = 7")).ShouldBe(["aa", "1", "sync"]);
		(await store.AnyActivityAsync(token)).ShouldBeTrue();
		(await store.GetKnownActivityIdsAsync([7, 8], token)).ShouldBe([7L]);
	}

	[Fact]
	public async Task UpdateActivityMetaShouldCompareJsonNotTextAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		var store = factory.Services.GetRequiredService<IGarminRawStore>();
		var token = TestContext.Current.CancellationToken;
		var oldStart = new DateTime(2026, 12, 6, 7, 30, 0, DateTimeKind.Unspecified);
		var newStart = new DateTime(2026, 12, 6, 8, 0, 0, DateTimeKind.Unspecified);
		await store.InsertActivityAsync(7, """{"a": 1, "b": 2}""", "aa", oldStart, token);
		_time.Advance(TimeSpan.FromHours(1));

		// Act
		var same = await store.UpdateActivityMetaAsync(7, """{"b":2,   "a":1}""", oldStart, token);
		var changed = await store.UpdateActivityMetaAsync(7, """{"a": 5, "b": 2}""", newStart, token);

		// Assert
		same.ShouldBeNull();
		changed.ShouldBe(oldStart);
		var row = await ReadAsync(connection, "SELECT meta->>'a', start_time_local, fit_sha256, fetched_at FROM garmin_activity_raw WHERE activity_id = 7");
		row[0].ShouldBe("5");
		row[1].ShouldBe(newStart);
		row[2].ShouldBe("aa");
		((DateTime)row[3]).ShouldBe(_time.GetUtcNow().UtcDateTime);
	}

	[Fact]
	public async Task BlobStoreShouldKeepTheFirstBlobAsync()
	{
		// Arrange
		await using var factory = new AutonomicsWebApplicationFactory();
		var store = factory.Services.GetRequiredService<IActivityFitBlobStore>();
		var token = TestContext.Current.CancellationToken;
		byte[] first = [1, 2, 3];

		// Act
		var added = await store.AddAsync(5, first, token);
		var again = await store.AddAsync(5, [9, 9], token);

		// Assert
		added.ShouldBe(Convert.ToHexStringLower(SHA256.HashData(first)));
		again.ShouldBe(added);
		(await store.GetSha256Async(5, token)).ShouldBe(added);
		(await store.GetSha256Async(6, token)).ShouldBeNull();
	}

	[Fact]
	public async Task RunStoreShouldReturnTheResumeDayOfTheNewestSuccessAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		var runs = factory.Services.GetRequiredService<ISyncRunStore>();
		var token = TestContext.Current.CancellationToken;
		var window = new DateOnly(2026, 12, 9);
		var resume = new DateOnly(2026, 11, 20);
		var first = await runs.StartRunAsync(SyncTrigger.Schedule, resume, window, "Connected", token);
		await runs.FinishRunAsync(first.Id, new SyncRunFinish(SyncRunStatus.Partial, null, 3, 1, 2, "{}", "2 failures", resume), token);
		_time.Advance(TimeSpan.FromMinutes(5));
		var failed = await runs.StartRunAsync(SyncTrigger.Manual, resume, window, "Connected", token);
		await runs.FinishRunAsync(failed.Id, new SyncRunFinish(SyncRunStatus.Failed, null, 0, 0, 1, "{}", "ServerError at steps 2026-12-09", new DateOnly(2026, 11, 1)), token);

		// Act
		var afterPartial = await runs.GetLastSuccessAsync(token);
		_time.Advance(TimeSpan.FromMinutes(5));
		var second = await runs.StartRunAsync(SyncTrigger.Manual, resume, window, "Connected", token);
		await runs.FinishRunAsync(second.Id, new SyncRunFinish(SyncRunStatus.Succeeded, null, 3, 1, 0, "{}", null), token);
		var afterSuccess = await runs.GetLastSuccessAsync(token);

		// Assert
		afterPartial.ShouldBe(new SyncSuccess(first.StartedAt, window, resume));
		afterSuccess.ShouldBe(new SyncSuccess(second.StartedAt, window, null));
		(await ReadAsync(connection, $"SELECT resume_from FROM sync_runs WHERE id = {first.Id}")).ShouldBe([resume]);
	}

	[Fact]
	public async Task RunStoreShouldPlanFromTheNewestSuccessAndAbandonRunningRowsAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		var runs = factory.Services.GetRequiredService<ISyncRunStore>();
		var token = TestContext.Current.CancellationToken;
		var window = new DateOnly(2026, 12, 9);
		var okay = await runs.StartRunAsync(SyncTrigger.Schedule, window.AddDays(-6), window, "Connected", token);
		await runs.FinishRunAsync(okay.Id, new SyncRunFinish(SyncRunStatus.Partial, null, 3, 1, 2, """{"requests":5}""", "2 failures"), token);
		_time.Advance(TimeSpan.FromMinutes(5));
		var failed = await runs.StartRunAsync(SyncTrigger.Manual, window.AddDays(-6), window, "Connected", token);
		await runs.FinishRunAsync(failed.Id, new SyncRunFinish(SyncRunStatus.Failed, null, 0, 0, 1, "{}", "RateLimited at activities page 0"), token);
		_time.Advance(TimeSpan.FromMinutes(5));
		var dead = await runs.StartRunAsync(SyncTrigger.Manual, window.AddDays(-6), window, "Connected", token);

		// Act
		var success = await runs.GetLastSuccessAsync(token);
		var stop = await runs.GetLastStopAsync(token);
		var abandoned = await runs.AbandonRunningAsync(token);

		// Assert
		success.ShouldBe(new SyncSuccess(okay.StartedAt, window, null));
		stop.ShouldBe(failed.StartedAt);
		abandoned.ShouldBe(1);
		var rows = await runs.RecentAsync(10, token);
		rows.Single(r => r.Id == dead.Id).Status.ShouldBe(SyncRunStatus.Failed);
		rows.Single(r => r.Id == dead.Id).Error.ShouldBe("Abandoned");
		(await ReadAsync(connection, $"SELECT failures, counts::text, auth_status FROM sync_runs WHERE id = {okay.Id}")).ShouldBe([2, """{"requests": 5}""", "Connected"]);
	}

	[Fact]
	public async Task AnOutageStopShouldCountAsAStopAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		var runs = factory.Services.GetRequiredService<ISyncRunStore>();
		var token = TestContext.Current.CancellationToken;
		var window = new DateOnly(2026, 12, 9);
		var outage = await runs.StartRunAsync(SyncTrigger.Schedule, window.AddDays(-6), window, "Connected", token);
		await runs.FinishRunAsync(outage.Id, new SyncRunFinish(SyncRunStatus.Failed, null, 0, 0, 1, "{}", "Outage at stats_and_body 2026-12-09"), token);

		// Act
		var stop = await runs.GetLastStopAsync(token);
		var rows = await runs.RecentAsync(10, token);

		// Assert
		stop.ShouldBe(outage.StartedAt);
		rows.Single().CoolDownUntil.ShouldNotBeNull();
	}

	private static async Task ExecuteAsync(string connection, string sql)
	{
		await using var source = NpgsqlDataSource.Create(connection);
		await using var command = source.CreateCommand(sql);
		await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
	}

	private static async Task<object[]> ReadAsync(string connection, string sql)
	{
		await using var source = NpgsqlDataSource.Create(connection);
		await using var command = source.CreateCommand(sql);
		await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
		(await reader.ReadAsync(TestContext.Current.CancellationToken)).ShouldBeTrue();
		var values = new object[reader.FieldCount];
		reader.GetValues(values);
		return values;
	}
}
