using System.Security.Cryptography;
using System.Text.Json.Nodes;

using Autonomics.Testing;

using Microsoft.Extensions.Time.Testing;

using Npgsql;

using Shouldly;

using Xunit;

namespace Autonomics.Seeder.ComponentTests;

public sealed class SeedComponentTests(PostgresFixture postgres) : IDisposable
{
	private static readonly string[] Tables = ["garmin_daily_raw", "garmin_activity_raw", "garmin_profile_raw", "fitindex_uploads"];

	private readonly ArchiveBuilder _archive = new();
	private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));

	[Fact]
	public async Task SeedShouldLoadEveryRawTableFromTheArchiveAsync()
	{
		// Arrange
		_archive.WithValidContent();
		var connection = await postgres.CreateDatabaseAsync();
		var instant = _time.GetUtcNow();

		// Act
		var run = await SeedRun.ExecuteAsync(connection, _archive.Root, _time);

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("garmin_daily_raw").ShouldBe([0, 3, 0, 0, 0, 3]);
		run.Row("garmin_activity_raw").ShouldBe([0, 2, 0, 0, 0, 2]);
		run.Row("garmin_profile_raw").ShouldBe([0, 2, 0, 0, 0, 2]);
		run.Row("fitindex_uploads").ShouldBe([0, 2, 0, 0, 0, 2]);
		run.Output.ShouldNotContain("invented-scale-export");
		run.Output.ShouldNotContain("invented-tape-export");

		var daily = await QueryAsync(connection, "select date::text, endpoint, payload::text, fetched_at, source from garmin_daily_raw order by date, endpoint");
		daily.Select(r => $"{r[0]} {r[1]}").ShouldBe(["2026-01-01 sleep", "2026-01-02 hrv", "2026-01-02 sleep"]);
		JsonNode.DeepEquals(JsonNode.Parse((string)daily[0][2]!), JsonNode.Parse("""{"score": 80, "stages": [1, 2, 3]}""")).ShouldBeTrue();
		daily.ShouldAllBe(r => Instant(r[3]) == instant && (string)r[4]! == "archive");

		var activities = await QueryAsync(connection, "select activity_id, fit_sha256, start_time_local, fetched_at, source from garmin_activity_raw order by activity_id");
		activities[0][1].ShouldBe(Convert.ToHexStringLower(SHA256.HashData(_archive.ReadBytes("garmin/activities/42.zip"))));
		activities[1][1].ShouldBe(DBNull.Value);
		activities[0][2].ShouldBe(new DateTime(2026, 1, 5, 7, 30, 15, DateTimeKind.Unspecified));
		activities.ShouldAllBe(r => Instant(r[3]) == instant && (string)r[4]! == "archive");

		var profiles = await QueryAsync(connection, "select kind, payload::text, source from garmin_profile_raw order by kind");
		profiles.Select(r => (string)r[0]!).ShouldBe(["devices", "user_profile"]);
		profiles.ShouldAllBe(r => (string)r[2]! == "archive");

		var uploads = await QueryAsync(connection, "select kind, filename, raw_csv, sha256, uploaded_at from fitindex_uploads order by kind");
		uploads.Select(r => (string)r[0]!).ShouldBe(["scale", "tape"]);
		foreach (var upload in uploads)
		{
			var sha = (string)upload[3]!;
			upload[1].ShouldBe($"{upload[0]}-{sha[..12]}.csv");
			((string)upload[2]!)[0].ShouldBe('﻿');
			Instant(upload[4]).ShouldBe(instant);
		}

		uploads[0][3].ShouldBe(Convert.ToHexStringLower(SHA256.HashData(_archive.ReadBytes("fitindex/invented-scale-export.csv"))));
	}

	[Fact]
	public async Task SeedTwiceShouldInsertAndUpdateNothingAsync()
	{
		// Arrange
		_archive.WithValidContent();
		var connection = await postgres.CreateDatabaseAsync();
		await SeedRun.ExecuteAsync(connection, _archive.Root, _time);
		var before = await FetchedAtAsync(connection);
		_time.Advance(TimeSpan.FromHours(3));

		// Act
		var second = await SeedRun.ExecuteAsync(connection, _archive.Root, _time);

		// Assert
		second.ExitCode.ShouldBe(0, second.Output);
		second.Row("garmin_daily_raw").ShouldBe([3, 0, 0, 0, 3, 3]);
		second.Row("garmin_activity_raw").ShouldBe([2, 0, 0, 0, 2, 2]);
		second.Row("garmin_profile_raw").ShouldBe([2, 0, 0, 0, 2, 2]);
		second.Row("fitindex_uploads").ShouldBe([2, 0, 0, 0, 2, 2]);
		(await FetchedAtAsync(connection)).ShouldBe(before);
	}

	[Fact]
	public async Task SeedShouldUpdateOnlyARowWhosePayloadChangedAsync()
	{
		// Arrange
		_archive.WithValidContent();
		var connection = await postgres.CreateDatabaseAsync();
		var first = _time.GetUtcNow();
		await SeedRun.ExecuteAsync(connection, _archive.Root, _time);
		_time.Advance(TimeSpan.FromHours(3));
		var second = _time.GetUtcNow();
		_archive.Write("garmin/metrics/sleep/2026-01-01.json", """{"score": 81, "stages": [1, 2, 3]}""");
		_archive.Write("garmin/metrics/hrv/2026-01-02.json", "{\n\t\"status\":   \"BALANCED\",\n\t\"weeklyAvg\": 55\n}\n");

		// Act
		var run = await SeedRun.ExecuteAsync(connection, _archive.Root, _time);

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("garmin_daily_raw").ShouldBe([3, 0, 1, 0, 2, 3]);
		var rows = await QueryAsync(connection, "select endpoint, date::text, fetched_at from garmin_daily_raw order by date, endpoint");
		rows.Select(r => Instant(r[2])).ShouldBe([second, first, first]);
	}

	[Fact]
	public async Task DryRunShouldReportCountsAndWriteNothingAsync()
	{
		// Arrange
		_archive.WithValidContent();
		var connection = await postgres.CreateDatabaseAsync();

		// Act
		var run = await SeedRun.ExecuteAsync(connection, _archive.Root, _time, "--dry-run");

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Output.ShouldContain("DRY RUN");
		run.Row("garmin_daily_raw").ShouldBe([0, 3, 0, 0, 0, 3]);
		run.Row("garmin_activity_raw").ShouldBe([0, 2, 0, 0, 0, 2]);
		run.Row("garmin_profile_raw").ShouldBe([0, 2, 0, 0, 0, 2]);
		run.Row("fitindex_uploads").ShouldBe([0, 2, 0, 0, 0, 2]);
		(await RowCountsAsync(connection)).ShouldBe([0, 0, 0, 0]);
	}

	[Fact]
	public async Task DryRunOnASeededDatabaseShouldReportTheUpdatesAndChangeNothingAsync()
	{
		// Arrange
		_archive.WithValidContent();
		var connection = await postgres.CreateDatabaseAsync();
		await SeedRun.ExecuteAsync(connection, _archive.Root, _time);
		var before = await FetchedAtAsync(connection);
		_time.Advance(TimeSpan.FromHours(3));
		_archive.Write("garmin/metrics/sleep/2026-01-01.json", """{"score": 81, "stages": [1, 2, 3]}""");

		// Act
		var run = await SeedRun.ExecuteAsync(connection, _archive.Root, _time, "--dry-run");

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("garmin_daily_raw").ShouldBe([3, 0, 1, 0, 2, 3]);
		(await FetchedAtAsync(connection)).ShouldBe(before);
		(await QueryAsync(connection, "select payload::text from garmin_daily_raw where endpoint = 'sleep' and date = '2026-01-01'"))[0][0].ShouldBe("""{"score": 80, "stages": [1, 2, 3]}""");
	}

	[Fact]
	public async Task SeedShouldUpdateAnActivityWhoseZipChangedUnderAnUnchangedSummaryAsync()
	{
		// Arrange
		_archive.WithValidContent();
		var connection = await postgres.CreateDatabaseAsync();
		await SeedRun.ExecuteAsync(connection, _archive.Root, _time);
		_time.Advance(TimeSpan.FromHours(3));
		_archive.WriteBytes("garmin/activities/42.zip", [0x50, 0x4B, 0x03, 0x04, 9, 9, 9]);
		_archive.WriteBytes("garmin/activities/43.zip", [0x50, 0x4B, 0x03, 0x04, 7]);

		// Act
		var run = await SeedRun.ExecuteAsync(connection, _archive.Root, _time);

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("garmin_activity_raw").ShouldBe([2, 0, 2, 0, 0, 2]);
		var rows = await QueryAsync(connection, "select fit_sha256 from garmin_activity_raw order by activity_id");
		rows[0][0].ShouldBe(Convert.ToHexStringLower(SHA256.HashData(_archive.ReadBytes("garmin/activities/42.zip"))));
		rows[1][0].ShouldBe(Convert.ToHexStringLower(SHA256.HashData(_archive.ReadBytes("garmin/activities/43.zip"))));
	}

	[Fact]
	public async Task SeedShouldStoreTwoCsvFilesWithIdenticalBytesOnceAsync()
	{
		// Arrange
		_archive.WithValidContent();
		_archive.WriteBytes("fitindex/invented-copy-of-scale.csv", _archive.ReadBytes("fitindex/invented-scale-export.csv"));
		var connection = await postgres.CreateDatabaseAsync();

		// Act
		var run = await SeedRun.ExecuteAsync(connection, _archive.Root, _time);

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("fitindex_uploads").ShouldBe([0, 2, 0, 0, 0, 2]);
		(await RowCountsAsync(connection)).ShouldBe([3, 2, 2, 2]);
	}

	[Theory]
	[InlineData("garmin/metrics/bogus/2026-01-01.json", "{}", "garmin/metrics/bogus")]
	[InlineData("garmin/metrics/sleep/not-a-date.json", "{}", "garmin/metrics/sleep/not-a-date.json")]
	[InlineData("garmin/activities/44_meta.json", """{"activityId": 45, "startTimeLocal": "2026-01-06 18:00:00"}""", "garmin/activities/44_meta.json")]
	[InlineData("garmin/activities/44_meta.json", """{"activityId": 44, "startTimeLocal": "06/01/2026"}""", "garmin/activities/44_meta.json")]
	[InlineData("fitindex/invented-unknown.csv", "Nope,Header\n1,2\n", "fitindex/(name withheld)")]
	[InlineData("garmin/metrics/hrv/2026-01-09.json", """{"truncated": """, "garmin/metrics/hrv/2026-01-09.json is not valid UTF-8 JSON")]
	[InlineData("garmin/metrics/hrv/2026-01-09.json", """{"text": "a\u0000b"}""", "garmin/metrics/hrv/2026-01-09.json holds a \\u0000 escape")]
	[InlineData("garmin/metrics/hrv/2026-01-09.json", """{"text": "a\ud800b"}""", "garmin/metrics/hrv/2026-01-09.json is not valid UTF-8 JSON")]
	[InlineData("garmin/activities/0044_meta.json", """{"activityId": 44, "startTimeLocal": "2026-01-06 18:00:00"}""", "garmin/activities/0044_meta.json")]
	public async Task SeedShouldRefuseAnInvalidArchiveWithNothingWrittenAsync(string badFile, string content, string expectedMessage)
	{
		// Arrange
		_archive.WithValidContent();
		_archive.Write(badFile, content);
		var connection = await postgres.CreateDatabaseAsync();

		// Act
		var run = await SeedRun.ExecuteAsync(connection, _archive.Root, _time);

		// Assert
		run.ExitCode.ShouldBe(1, run.Output);
		run.Output.ShouldContain(expectedMessage);
		run.Output.ShouldContain("Nothing was written.");
		run.Output.ShouldNotContain("invented-unknown");
		(await RowCountsAsync(connection)).ShouldBe([0, 0, 0, 0]);
	}

	[Fact]
	public async Task SeedShouldRefuseACsvThatIsNotUtf8WithoutNamingItAsync()
	{
		// Arrange
		_archive.WithValidContent();
		_archive.WriteBytes("fitindex/invented-latin1.csv", [.. "Time of Measurement,Weight(kg)\n"u8, 0xE9, 0xFF]);
		var connection = await postgres.CreateDatabaseAsync();

		// Act
		var run = await SeedRun.ExecuteAsync(connection, _archive.Root, _time);

		// Assert
		run.ExitCode.ShouldBe(1, run.Output);
		run.Output.ShouldContain("fitindex/(name withheld) is not valid UTF-8");
		run.Output.ShouldContain("Nothing was written.");
		run.Output.ShouldNotContain("invented-latin1");
		(await RowCountsAsync(connection)).ShouldBe([0, 0, 0, 0]);
	}

	[Fact]
	public async Task SeedShouldKeepASyncRowWhoseArchivePayloadDiffersAsync()
	{
		// Arrange: every raw table holds a newer sync row next to an archive row, and the archive differs from both.
		_archive.WithValidContent();
		var connection = await postgres.CreateDatabaseAsync();
		await SeedRun.ExecuteAsync(connection, _archive.Root, _time);
		const string markSync = """
			update garmin_daily_raw set source = 'sync', payload = '{"score":91}', fetched_at = '2026-12-08T08:00:00Z' where endpoint = 'sleep' and date = '2026-01-01';
			update garmin_activity_raw set source = 'sync', meta = meta || '{"extra":1}', fit_sha256 = 'abc', fetched_at = '2026-12-08T08:00:00Z' where activity_id = 42;
			update garmin_activity_raw set source = 'sync', fit_sha256 = 'zzz', fetched_at = '2026-12-08T08:00:00Z' where activity_id = 43;
			update garmin_profile_raw set source = 'sync', payload = '{"displayName":"x"}', fetched_at = '2026-12-08T08:00:00Z' where kind = 'user_profile'
			""";
		await ExecuteAsync(connection, markSync);
		var before = await SnapshotAsync(connection);
		_time.Advance(TimeSpan.FromHours(3));
		_archive.Write("garmin/metrics/sleep/2026-01-02.json", """{"score": 1}""");
		_archive.Write("garmin/metrics/devices.json", """[{"deviceId": 9}]""");

		// Act
		var run = await SeedRun.ExecuteAsync(connection, _archive.Root, _time);

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("garmin_daily_raw").ShouldBe([3, 0, 1, 1, 1, 3]);
		run.Row("garmin_activity_raw").ShouldBe([2, 0, 0, 2, 0, 2]);
		run.Row("garmin_profile_raw").ShouldBe([2, 0, 1, 1, 0, 2]);
		run.Output.ShouldContain("kept 4 row(s)");
		run.Output.ShouldContain("garmin_daily_raw: 1 sync row kept");
		run.Output.ShouldContain("garmin_profile_raw: 1 sync row kept");
		run.Output.ShouldContain("garmin_activity_raw: 2 sync rows kept");
		run.Output.ShouldContain("Kept");
		run.Output.ShouldNotContain("Kept sync");
		var after = await SnapshotAsync(connection);
		after.Where(r => r.Contains("sync", StringComparison.Ordinal)).ShouldBe(before.Where(r => r.Contains("sync", StringComparison.Ordinal)));
		after.Single(r => r.StartsWith("daily|2026-01-02|sleep", StringComparison.Ordinal)).ShouldContain("archive");
		after.Single(r => r.StartsWith("daily|2026-01-02|sleep", StringComparison.Ordinal)).ShouldContain("2026-12-09 13:00:00");
	}

	[Fact]
	public async Task SeedShouldCountAnEqualSyncRowAsUnchangedAsync()
	{
		// Arrange
		_archive.WithValidContent();
		var connection = await postgres.CreateDatabaseAsync();
		await SeedRun.ExecuteAsync(connection, _archive.Root, _time);
		await ExecuteAsync(connection, "update garmin_daily_raw set source = 'sync', fetched_at = '2026-12-08T08:00:00Z' where endpoint = 'sleep' and date = '2026-01-01'");
		var before = await SnapshotAsync(connection);
		_time.Advance(TimeSpan.FromHours(3));
		_archive.Write("garmin/metrics/sleep/2026-01-01.json", "{\n  \"stages\": [1, 2, 3],\n  \"score\": 80\n}");

		// Act
		var run = await SeedRun.ExecuteAsync(connection, _archive.Root, _time);

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("garmin_daily_raw").ShouldBe([3, 0, 0, 0, 3, 3]);
		run.Output.ShouldNotContain("sync row");
		(await SnapshotAsync(connection)).ShouldBe(before);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task DryRunShouldReportKeptSyncRowsAndWriteNothingAsync(bool equal)
	{
		// Arrange
		_archive.WithValidContent();
		var connection = await postgres.CreateDatabaseAsync();
		await SeedRun.ExecuteAsync(connection, _archive.Root, _time);
		await ExecuteAsync(connection, "update garmin_daily_raw set source = 'sync', fetched_at = '2026-12-08T08:00:00Z'");
		if (!equal)
		{
			await ExecuteAsync(connection, "update garmin_daily_raw set payload = '{\"score\":91}' where endpoint = 'sleep' and date = '2026-01-01'");
		}

		var before = await SnapshotAsync(connection);

		// Act
		var run = await SeedRun.ExecuteAsync(connection, _archive.Root, _time, "--dry-run");

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("garmin_daily_raw").ShouldBe(equal ? [3, 0, 0, 0, 3, 3] : [3, 0, 0, 1, 2, 3]);
		(await SnapshotAsync(connection)).ShouldBe(before);
	}

	public void Dispose() => _archive.Dispose();

	private static async Task ExecuteAsync(string connection, string sql)
	{
		await using var source = new NpgsqlConnection(connection);
		await source.OpenAsync(TestContext.Current.CancellationToken);
		await using var command = new NpgsqlCommand(sql, source);
		await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
	}

	private static async Task<string[]> SnapshotAsync(string connection)
	{
		const string sql = """
			select concat_ws('|', 'daily', date, endpoint, payload, fetched_at, source) from garmin_daily_raw
			union all select concat_ws('|', 'activity', activity_id, meta, fit_sha256, start_time_local, fetched_at, source) from garmin_activity_raw
			union all select concat_ws('|', 'profile', kind, payload, fetched_at, source) from garmin_profile_raw
			order by 1
			""";
		var rows = await QueryAsync(connection, sql);
		return [.. rows.Select(r => (string)r[0]!)];
	}

	private static DateTimeOffset Instant(object? timestamptz) => new(DateTime.SpecifyKind((DateTime)timestamptz!, DateTimeKind.Utc));

	private static async Task<List<object?[]>> QueryAsync(string connection, string sql)
	{
		await using var source = new NpgsqlConnection(connection);
		await source.OpenAsync(TestContext.Current.CancellationToken);
		await using var command = new NpgsqlCommand(sql, source);
		await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
		var rows = new List<object?[]>();
		while (await reader.ReadAsync(TestContext.Current.CancellationToken))
		{
			var row = new object?[reader.FieldCount];
			reader.GetValues(row!);
			rows.Add(row);
		}

		return rows;
	}

	private static async Task<long[]> RowCountsAsync(string connection)
	{
		var counts = new List<long>();
		foreach (var table in Tables)
		{
			counts.Add((long)(await QueryAsync(connection, $"select count(*) from {table}"))[0][0]!);
		}

		return [.. counts];
	}

	private static async Task<string> FetchedAtAsync(string connection)
	{
		var rows = await QueryAsync(
			connection,
			"select string_agg(t, ',' order by t) from (select fetched_at::text t from garmin_daily_raw union all select fetched_at::text from garmin_activity_raw union all select fetched_at::text from garmin_profile_raw union all select uploaded_at::text from fitindex_uploads) x");
		return (string)rows[0][0]!;
	}
}
