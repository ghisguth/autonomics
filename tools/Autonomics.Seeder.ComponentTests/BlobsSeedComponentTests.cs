using System.IO.Compression;
using System.Security.Cryptography;

using Autonomics.Testing;

using Microsoft.Extensions.Time.Testing;

using Npgsql;

using Shouldly;

using Xunit;

namespace Autonomics.Seeder.ComponentTests;

public sealed class BlobsSeedComponentTests(PostgresFixture postgres) : IDisposable
{
	private readonly ArchiveBuilder _archive = new();
	private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));

	[Fact]
	public async Task BlobsSeedShouldLoadEveryZipVerbatimWithItsSha256Async()
	{
		// Arrange
		_archive.WithValidContent();
		AddZip(41, "first");
		var connection = await postgres.CreateBlobDatabaseAsync();
		var instant = _time.GetUtcNow();

		// Act
		var run = await RunAsync(connection);

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("activity_fit_blobs").ShouldBe([0, 2, 0, 0, 0, 2]);
		run.Output.ShouldNotContain("have no <id>_meta.json");
		run.Output.ShouldContain("Kept");
		run.Output.ShouldNotContain("Kept sync");
		var rows = await QueryAsync(connection, "select activity_id, sha256, zip_bytes, created_at from activity_fit_blobs order by activity_id");
		rows.Select(r => (long)r[0]!).ShouldBe([41, 42]);
		foreach (var row in rows)
		{
			var expected = _archive.ReadBytes($"garmin/activities/{row[0]}.zip");
			((byte[])row[2]!).ShouldBe(expected);
			row[1].ShouldBe(Convert.ToHexStringLower(SHA256.HashData(expected)));
			Instant(row[3]).ShouldBe(instant);
		}
	}

	[Fact]
	public async Task BlobsSeedTwiceShouldInsertAndUpdateNothingAsync()
	{
		// Arrange
		_archive.WithValidContent();
		AddZip(41, "first");
		var connection = await postgres.CreateBlobDatabaseAsync();
		await RunAsync(connection);
		var before = await CreatedAtAsync(connection);
		_time.Advance(TimeSpan.FromHours(3));

		// Act
		var run = await RunAsync(connection);

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("activity_fit_blobs").ShouldBe([2, 0, 0, 0, 2, 2]);
		(await CreatedAtAsync(connection)).ShouldBe(before);
	}

	[Fact]
	public async Task BlobsSeedShouldUpdateOnlyAZipWhoseBytesChangedAsync()
	{
		// Arrange
		_archive.WithValidContent();
		AddZip(41, "first");
		var connection = await postgres.CreateBlobDatabaseAsync();
		var first = _time.GetUtcNow();
		await RunAsync(connection);
		_time.Advance(TimeSpan.FromHours(3));
		var second = _time.GetUtcNow();
		AddZip(41, "rewritten");

		// Act
		var run = await RunAsync(connection);

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("activity_fit_blobs").ShouldBe([2, 0, 1, 0, 1, 2]);
		var rows = await QueryAsync(connection, "select activity_id, sha256, created_at from activity_fit_blobs order by activity_id");
		rows[0][1].ShouldBe(Convert.ToHexStringLower(SHA256.HashData(_archive.ReadBytes("garmin/activities/41.zip"))));
		rows.Select(r => Instant(r[2])).ShouldBe([second, first]);
	}

	[Fact]
	public async Task BlobsDryRunShouldReportCountsAndWriteNothingAsync()
	{
		// Arrange
		_archive.WithValidContent();
		AddZip(41, "first");
		var connection = await postgres.CreateBlobDatabaseAsync();

		// Act
		var run = await RunAsync(connection, "--dry-run");

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Output.ShouldContain("DRY RUN");
		run.Row("activity_fit_blobs").ShouldBe([0, 2, 0, 0, 0, 2]);
		(await QueryAsync(connection, "select count(*) from activity_fit_blobs"))[0][0].ShouldBe(0L);
	}

	[Fact]
	public async Task BlobsSeedShouldLoadTwoZipsWithIdenticalBytesAsync()
	{
		// Arrange
		_archive.WithValidContent();
		AddZip(41, "first");
		_archive.WriteBytes("garmin/activities/8.zip", _archive.ReadBytes("garmin/activities/41.zip"));
		var connection = await postgres.CreateBlobDatabaseAsync();

		// Act
		var run = await RunAsync(connection);

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		var rows = await QueryAsync(connection, "select activity_id, sha256 from activity_fit_blobs order by activity_id");
		rows.Select(r => (long)r[0]!).ShouldBe([8, 41, 42]);
		rows.Where(r => (long)r[0]! is 8 or 41).Select(r => (string)r[1]!).Distinct().Count().ShouldBe(1);
	}

	[Fact]
	public async Task BlobsSeedShouldRefuseAnInvalidArchiveWithNothingWrittenAsync()
	{
		// Arrange
		_archive.WithValidContent();
		AddZip(41, "first");
		_archive.WriteBytes("garmin/activities/abc.zip", [0x50, 0x4B, 1]);
		_archive.WriteBytes("garmin/activities/7.zip", []);
		var connection = await postgres.CreateBlobDatabaseAsync();

		// Act
		var run = await RunAsync(connection);

		// Assert
		run.ExitCode.ShouldBe(1, run.Output);
		run.Output.ShouldContain("garmin/activities/abc.zip");
		run.Output.ShouldContain("garmin/activities/7.zip");
		run.Output.ShouldNotContain("garmin/activities/41.zip");
		run.Output.ShouldContain("Nothing was written.");
		(await QueryAsync(connection, "select count(*) from activity_fit_blobs"))[0][0].ShouldBe(0L);
	}

	[Fact]
	public async Task SeedAndBlobsSeedShouldAgreeOnFitSha256Async()
	{
		// Arrange: 41 and 42 have meta and zip, 43 meta only, 44 zip only.
		_archive.WithValidContent();
		AddZip(41, "first");
		AddZip(44, "orphan", writeMeta: false);
		var main = await postgres.CreateDatabaseAsync();
		var blobs = await postgres.CreateBlobDatabaseAsync();

		// Act
		var seed = await SeedRun.ExecuteAsync(main, _archive.Root, _time);
		var blobRun = await RunAsync(blobs);

		// Assert
		seed.ExitCode.ShouldBe(0, seed.Output);
		blobRun.ExitCode.ShouldBe(0, blobRun.Output);
		blobRun.Output.ShouldContain("1 zips have no <id>_meta.json");
		(await PairsAsync(main, "select activity_id, fit_sha256 from garmin_activity_raw where fit_sha256 is not null order by 1")).Count.ShouldBe(2);
		(await PairsAsync(blobs, "select activity_id, sha256 from activity_fit_blobs where activity_id <> 44 order by 1"))
			.ShouldBe(await PairsAsync(main, "select activity_id, fit_sha256 from garmin_activity_raw where fit_sha256 is not null order by 1"));
		(await QueryAsync(blobs, "select count(*) from activity_fit_blobs"))[0][0].ShouldBe(3L);
		(await QueryAsync(main, "select count(*) from garmin_activity_raw where activity_id = 44"))[0][0].ShouldBe(0L);

		// Act: one zip rewritten under an unchanged meta, both commands re-run.
		_time.Advance(TimeSpan.FromHours(3));
		AddZip(42, "rewritten", writeMeta: false);
		var seedAgain = await SeedRun.ExecuteAsync(main, _archive.Root, _time);
		var blobAgain = await RunAsync(blobs);

		// Assert
		seedAgain.Row("garmin_activity_raw").ShouldBe([3, 0, 1, 0, 2, 3]);
		blobAgain.Row("activity_fit_blobs").ShouldBe([3, 0, 1, 0, 2, 3]);
		(await PairsAsync(blobs, "select activity_id, sha256 from activity_fit_blobs where activity_id = 42"))
			.ShouldBe(await PairsAsync(main, "select activity_id, fit_sha256 from garmin_activity_raw where activity_id = 42"));
	}

	public void Dispose() => _archive.Dispose();

	private static DateTimeOffset Instant(object? timestamptz) => new(DateTime.SpecifyKind((DateTime)timestamptz!, DateTimeKind.Utc));

	private static async Task<List<string>> PairsAsync(string connection, string sql) =>
		[.. (await QueryAsync(connection, sql)).Select(r => $"{r[0]}|{r[1]}")];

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

	private static async Task<string> CreatedAtAsync(string connection) =>
		(string)(await QueryAsync(connection, "select string_agg(created_at::text, ',' order by activity_id) from activity_fit_blobs"))[0][0]!;

	private Task<SeedRun> RunAsync(string connection, params string[] extra) =>
		SeedRun.ExecuteCommandAsync("blobs-seed", connection, _archive.Root, _time, extra);

	/// <summary>Writes a real (tiny) zip with invented content, and the meta next to it unless told not to.</summary>
	private void AddZip(long id, string content, bool writeMeta = true)
	{
		using var stream = new MemoryStream();
		using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
		{
			var entry = zip.CreateEntry($"{id}.fit");
			using var writer = new StreamWriter(entry.Open());
			writer.Write(content);
		}

		_archive.WriteBytes($"garmin/activities/{id}.zip", stream.ToArray());
		if (writeMeta)
		{
			_archive.Write($"garmin/activities/{id}_meta.json", $$"""{"activityId": {{id}}, "startTimeLocal": "2026-01-07 06:00:00"}""");
		}
	}
}
