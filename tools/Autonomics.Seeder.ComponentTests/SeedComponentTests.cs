using System.Security.Cryptography;
using System.Text.Json.Nodes;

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
		run.Row("garmin_daily_raw").ShouldBe([0, 3, 0, 0, 3]);
		run.Row("garmin_activity_raw").ShouldBe([0, 2, 0, 0, 2]);
		run.Row("garmin_profile_raw").ShouldBe([0, 2, 0, 0, 2]);
		run.Row("fitindex_uploads").ShouldBe([0, 2, 0, 0, 2]);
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
		second.Row("garmin_daily_raw").ShouldBe([3, 0, 0, 3, 3]);
		second.Row("garmin_activity_raw").ShouldBe([2, 0, 0, 2, 2]);
		second.Row("garmin_profile_raw").ShouldBe([2, 0, 0, 2, 2]);
		second.Row("fitindex_uploads").ShouldBe([2, 0, 0, 2, 2]);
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
		run.Row("garmin_daily_raw").ShouldBe([3, 0, 1, 2, 3]);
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
		run.Row("garmin_daily_raw").ShouldBe([0, 3, 0, 0, 3]);
		run.Row("garmin_activity_raw").ShouldBe([0, 2, 0, 0, 2]);
		run.Row("garmin_profile_raw").ShouldBe([0, 2, 0, 0, 2]);
		run.Row("fitindex_uploads").ShouldBe([0, 2, 0, 0, 2]);
		(await RowCountsAsync(connection)).ShouldBe([0, 0, 0, 0]);
	}

	[Theory]
	[InlineData("garmin/metrics/bogus/2026-01-01.json", "{}")]
	[InlineData("garmin/metrics/sleep/not-a-date.json", "{}")]
	[InlineData("garmin/activities/44_meta.json", """{"activityId": 45, "startTimeLocal": "2026-01-06 18:00:00"}""")]
	[InlineData("fitindex/invented-unknown.csv", "Nope,Header\n1,2\n")]
	public async Task SeedShouldRefuseAnInvalidArchiveWithNothingWrittenAsync(string badFile, string content)
	{
		// Arrange
		_archive.WithValidContent();
		_archive.Write(badFile, content);
		var connection = await postgres.CreateDatabaseAsync();

		// Act
		var run = await SeedRun.ExecuteAsync(connection, _archive.Root, _time);

		// Assert
		run.ExitCode.ShouldBe(1, run.Output);
		run.Output.ShouldNotContain("invented-unknown");
		(await RowCountsAsync(connection)).ShouldBe([0, 0, 0, 0]);
	}

	public void Dispose() => _archive.Dispose();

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
