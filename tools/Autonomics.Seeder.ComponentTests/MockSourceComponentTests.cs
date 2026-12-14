using Autonomics.Testing;

using Microsoft.Extensions.Time.Testing;

using Npgsql;

using Shouldly;

using Xunit;

namespace Autonomics.Seeder.ComponentTests;

/// <summary>Rows the local mock sync wrote (<c>source = 'mock'</c>): invisible to the write-backs, replaced by the seed, removable with <c>mock-clean</c>.</summary>
public sealed class MockSourceComponentTests(PostgresFixture postgres) : IDisposable
{
	private readonly ArchiveBuilder _archive = new();
	private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));
	private readonly List<string> _targets = [];

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task SyncShouldSkipMockRowsAsync(bool dryRun)
	{
		// Arrange
		_archive.WithValidContent();
		var main = await postgres.CreateDatabaseAsync();
		await SeedRun.ExecuteAsync(main, _archive.Root, _time);
		await ExecuteAsync(main, "insert into garmin_daily_raw values ('2026-12-01', 'steps', '[1]', now(), 'mock')");
		await ExecuteAsync(main, "insert into garmin_activity_raw (activity_id, meta, start_time_local, fetched_at, source) values (900, '{}', '2026-12-01', now(), 'mock'), (-9, '{}', '2026-12-01', now(), 'mock')");
		await ExecuteAsync(main, "insert into garmin_profile_raw values ('gear', '[]', now(), 'mock')");
		await ExecuteAsync(main, "update garmin_profile_raw set source = 'sync' where kind = 'devices'");
		var target = NewTarget();
		string[] extra = dryRun ? ["--dry-run"] : [];

		// Act
		var run = await SeedRun.ExecuteCommandAsync("sync", main, target, _time, extra);

		// Assert: the counts and the files are those of the archive alone (-9 would refuse the run if it were read).
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("garmin_daily_raw").ShouldBe([3, 3, 0, 0]);
		run.Row("garmin_activity_raw").ShouldBe([2, 2, 0, 0]);
		run.Row("garmin_profile_raw").ShouldBe([2, 2, 0, 0]);
		Directory.Exists(Path.Combine(target, "garmin", "metrics", "steps")).ShouldBeFalse();
		File.Exists(Path.Combine(target, "garmin", "activities", "900_meta.json")).ShouldBeFalse();
		File.Exists(Path.Combine(target, "garmin", "metrics", "gear.json")).ShouldBeFalse();
		File.Exists(Path.Combine(target, "garmin", "metrics", "devices.json")).ShouldBe(!dryRun);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task BlobsSyncShouldSkipMockRowsAsync(bool dryRun)
	{
		// Arrange
		var blobs = await postgres.CreateBlobDatabaseAsync();
		await ExecuteAsync(blobs, "insert into activity_fit_blobs (activity_id, sha256, zip_bytes, source) values (7, 'aa', '\\x504b01'::bytea, 'archive'), (8, 'bb', '\\x504b02'::bytea, 'mock'), (-8, 'cc', '\\x504b03'::bytea, 'mock'), (9, 'dd', '\\x504b04'::bytea, 'sync')");
		var target = NewTarget();
		string[] extra = dryRun ? ["--dry-run"] : [];

		// Act
		var run = await SeedRun.ExecuteCommandAsync("blobs-sync", blobs, target, _time, extra);

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("activity_fit_blobs").ShouldBe([2, 2, 0, 0]);
		File.Exists(Path.Combine(target, "garmin", "activities", "8.zip")).ShouldBeFalse();
		File.Exists(Path.Combine(target, "garmin", "activities", "7.zip")).ShouldBe(!dryRun);
		File.Exists(Path.Combine(target, "garmin", "activities", "9.zip")).ShouldBe(!dryRun);
	}

	[Fact]
	public async Task SeedShouldReplaceAMockRowWithTheArchiveRowAsync()
	{
		// Arrange
		_archive.WithValidContent();
		var main = await postgres.CreateDatabaseAsync();
		await ExecuteAsync(main, "insert into garmin_daily_raw values ('2026-01-01', 'sleep', '{\"score\": 1}', now(), 'mock')");
		await ExecuteAsync(main, "insert into garmin_profile_raw values ('devices', '[]', now(), 'mock')");

		// Act
		var run = await SeedRun.ExecuteAsync(main, _archive.Root, _time);

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		(await QueryAsync(main, "select payload->>'score', source from garmin_daily_raw where date = '2026-01-01' and endpoint = 'sleep'")).ShouldBe([["80", "archive"]]);
		(await QueryAsync(main, "select source from garmin_profile_raw where kind = 'devices'")).ShouldBe([["archive"]]);
	}

	[Fact]
	public async Task BlobsSeedShouldRetagAnEqualBytesMockBlobAsync()
	{
		// Arrange
		_archive.WriteBytes("garmin/activities/41.zip", [0x50, 0x4B, 0x03, 0x04, 9]);
		var blobs = await postgres.CreateBlobDatabaseAsync();
		(await SeedRun.ExecuteCommandAsync("blobs-seed", blobs, _archive.Root, _time)).ExitCode.ShouldBe(0);
		await ExecuteAsync(blobs, "update activity_fit_blobs set source = 'mock'");
		_time.Advance(TimeSpan.FromHours(1));

		// Act
		var run = await SeedRun.ExecuteCommandAsync("blobs-seed", blobs, _archive.Root, _time);

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("activity_fit_blobs").ShouldBe([1, 0, 1, 0, 0, 1]);
		(await QueryAsync(blobs, "select source from activity_fit_blobs")).ShouldBe([["archive"]]);
	}

	[Fact]
	public async Task SeedShouldReplaceAnEqualPayloadMockRowAndReachAFixedPointAsync()
	{
		// Arrange
		_archive.WithValidContent();
		var main = await postgres.CreateDatabaseAsync();
		(await SeedRun.ExecuteAsync(main, _archive.Root, _time)).ExitCode.ShouldBe(0);
		await ExecuteAsync(main, "update garmin_daily_raw set source = 'mock' where date = '2026-01-01' and endpoint = 'sleep'");

		// Act
		var first = await SeedRun.ExecuteAsync(main, _archive.Root, _time);
		var second = await SeedRun.ExecuteAsync(main, _archive.Root, _time);

		// Assert
		first.ExitCode.ShouldBe(0, first.Output);
		first.Row("garmin_daily_raw").ShouldBe([3, 0, 1, 0, 2, 3]);
		(await QueryAsync(main, "select source from garmin_daily_raw where date = '2026-01-01' and endpoint = 'sleep'")).ShouldBe([["archive"]]);
		second.Row("garmin_daily_raw").ShouldBe([3, 0, 0, 0, 3, 3]);
	}

	[Fact]
	public async Task BlobsSeedShouldKeepASyncBlobWithDifferentBytesAsync()
	{
		// Arrange
		_archive.WriteBytes("garmin/activities/41.zip", [0x50, 0x4B, 0x03, 0x04, 9]);
		var blobs = await postgres.CreateBlobDatabaseAsync();
		(await SeedRun.ExecuteCommandAsync("blobs-seed", blobs, _archive.Root, _time)).ExitCode.ShouldBe(0);
		await ExecuteAsync(blobs, "update activity_fit_blobs set source = 'sync', sha256 = 'zz', zip_bytes = '\\x0102'::bytea");

		// Act
		var run = await SeedRun.ExecuteCommandAsync("blobs-seed", blobs, _archive.Root, _time);

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("activity_fit_blobs").ShouldBe([1, 0, 0, 1, 0, 1]);
		(await QueryAsync(blobs, "select source, sha256, zip_bytes from activity_fit_blobs")).ShouldBe([["sync", "zz", new byte[] { 1, 2 }]]);
	}

	[Fact]
	public async Task BlobsSeedShouldLeaveAnEqualBytesSyncBlobTaggedSyncAsync()
	{
		// Arrange
		_archive.WriteBytes("garmin/activities/41.zip", [0x50, 0x4B, 0x03, 0x04, 9]);
		var blobs = await postgres.CreateBlobDatabaseAsync();
		(await SeedRun.ExecuteCommandAsync("blobs-seed", blobs, _archive.Root, _time)).ExitCode.ShouldBe(0);
		await ExecuteAsync(blobs, "update activity_fit_blobs set source = 'sync'");

		// Act
		var run = await SeedRun.ExecuteCommandAsync("blobs-seed", blobs, _archive.Root, _time);

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("activity_fit_blobs").ShouldBe([1, 0, 0, 0, 1, 1]);
		(await QueryAsync(blobs, "select source from activity_fit_blobs")).ShouldBe([["sync"]]);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task MockCleanShouldDeleteProjectedMockActivitiesFirstAsync(bool dryRun)
	{
		// Arrange
		var (main, blobs) = await SeededWithMockRowsAsync();
		await ProjectActivitiesAsync(main);
		string[] extra = dryRun ? ["--dry-run"] : [];

		// Act
		var run = await CleanAsync(main, blobs, extra);

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("activities").ShouldBe([2, -1, 1]);
		run.Row("garmin_activity_raw").ShouldBe([2, -1, 1]);
		(await QueryAsync(main, "select activity_id from activities order by activity_id")).ShouldBe(dryRun ? [[1L], [2L]] : [[1L]]);
		(await QueryAsync(main, "select activity_id from strength_sets order by activity_id")).ShouldBe(dryRun ? [[1L], [2L]] : [[1L]]);
		(await QueryAsync(main, "select count(*) from garmin_activity_raw")).ShouldBe([[dryRun ? 2L : 1L]]);
	}

	[Fact]
	public async Task MigrationDownShouldDeleteMockRunsAndProjectedMockActivitiesAsync()
	{
		// Arrange
		var (main, _) = await SeededWithMockRowsAsync();
		await ProjectActivitiesAsync(main);
		await ExecuteAsync(main, "insert into garmin_activity_raw (activity_id, meta, start_time_local, fetched_at, source) values (3, '{}', '2026-12-01', now(), 'sync')");

		// Act
		await ExecuteAsync(main, MigrationDown("20261210000100_mock_source.sql"));

		// Assert
		(await QueryAsync(main, "select activity_id from activities order by activity_id")).ShouldBe([[1L]]);
		(await QueryAsync(main, "select activity_id from strength_sets")).ShouldBe([[1L]]);
		(await QueryAsync(main, "select activity_id from garmin_activity_raw order by activity_id")).ShouldBe([[1L], [3L]]);
		(await QueryAsync(main, "select count(*) from sync_runs")).ShouldBe([[2L]]);
		(await QueryAsync(main, "select count(*) from information_schema.columns where table_name = 'sync_runs' and column_name = 'source'")).ShouldBe([[0L]]);
	}

	[Fact]
	public async Task MockCleanShouldDeleteOnlyMockRowsAndRunsAsync()
	{
		// Arrange
		var (main, blobs) = await SeededWithMockRowsAsync();

		// Act
		var run = await CleanAsync(main, blobs);

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Row("garmin_daily_raw").ShouldBe([2, -1, 1]);
		run.Row("garmin_activity_raw").ShouldBe([2, -1, 1]);
		run.Row("garmin_profile_raw").ShouldBe([2, -1, 1]);
		run.Row("sync_runs").ShouldBe([3, -1, 2]);
		run.Row("activity_fit_blobs").ShouldBe([3, -1, 2]);
		(await QueryAsync(main, "select source from garmin_daily_raw")).ShouldBe([["archive"]]);
		(await QueryAsync(main, "select source from garmin_activity_raw")).ShouldBe([["archive"]]);
		(await QueryAsync(main, "select source from garmin_profile_raw")).ShouldBe([["archive"]]);
		(await QueryAsync(main, "select source from sync_runs order by id")).ShouldBe([["sync"], ["sync"]]);
		(await QueryAsync(blobs, "select activity_id from activity_fit_blobs order by activity_id")).ShouldBe([[1L], [3L]]);
	}

	[Fact]
	public async Task MockCleanDryRunShouldDeleteNothingAsync()
	{
		// Arrange
		var (main, blobs) = await SeededWithMockRowsAsync();

		// Act
		var run = await CleanAsync(main, blobs, "--dry-run");

		// Assert
		run.ExitCode.ShouldBe(0, run.Output);
		run.Output.ShouldContain("Nothing was deleted.");
		run.Row("garmin_daily_raw").ShouldBe([2, -1, 1]);
		(await QueryAsync(main, "select count(*) from garmin_daily_raw")).ShouldBe([[2L]]);
		(await QueryAsync(main, "select count(*) from garmin_activity_raw")).ShouldBe([[2L]]);
		(await QueryAsync(main, "select count(*) from garmin_profile_raw")).ShouldBe([[2L]]);
		(await QueryAsync(main, "select count(*) from sync_runs")).ShouldBe([[3L]]);
		(await QueryAsync(blobs, "select count(*) from activity_fit_blobs")).ShouldBe([[3L]]);
	}

	public void Dispose()
	{
		_archive.Dispose();
		foreach (var target in _targets.Where(Directory.Exists))
		{
			Directory.Delete(target, recursive: true);
		}
	}

	private static async Task ExecuteAsync(string connection, string sql)
	{
		await using var source = new NpgsqlConnection(connection);
		await source.OpenAsync(TestContext.Current.CancellationToken);
		await using var command = new NpgsqlCommand(sql, source);
		await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
	}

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

	private static async Task ProjectActivitiesAsync(string main)
	{
		await ExecuteAsync(main, "insert into activities (activity_id, start_time_local, date, hr_source, projector_version, projected_at) values (1, '2026-12-01', '2026-12-01', 'unknown', 1, now()), (2, '2026-12-01', '2026-12-01', 'unknown', 1, now())");
		await ExecuteAsync(main, "insert into strength_sets (activity_id, ordinal, exercise, projector_version, projected_at) values (1, 0, 'squat', 1, now()), (2, 0, 'squat', 1, now())");
	}

	private static string MigrationDown(string file)
	{
		var directory = new DirectoryInfo(AppContext.BaseDirectory);
		while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Autonomics.slnx")))
		{
			directory = directory.Parent;
		}

		var text = File.ReadAllText(Path.Combine(directory!.FullName, "db", "migrations", file));
		const string marker = "-- migrate:down";
		return text[(text.IndexOf(marker, StringComparison.Ordinal) + marker.Length)..];
	}

	private Task<SeedRun> CleanAsync(string main, string blobs, params string[] extra) =>
		SeedRun.ExecuteCommandAsync("mock-clean", main, _archive.Root, _time, ["--blobs-connection", blobs, .. extra]);

	private async Task<(string Main, string Blobs)> SeededWithMockRowsAsync()
	{
		var main = await postgres.CreateDatabaseAsync();
		var blobs = await postgres.CreateBlobDatabaseAsync();
		await ExecuteAsync(main, "insert into garmin_daily_raw values ('2026-12-01', 'steps', '[1]', now(), 'archive'), ('2026-12-02', 'steps', '[2]', now(), 'mock')");
		await ExecuteAsync(main, "insert into garmin_activity_raw (activity_id, meta, start_time_local, fetched_at, source) values (1, '{}', '2026-12-01', now(), 'archive'), (2, '{}', '2026-12-01', now(), 'mock')");
		await ExecuteAsync(main, "insert into garmin_profile_raw values ('gear', '[]', now(), 'archive'), ('devices', '[]', now(), 'mock')");
		await ExecuteAsync(main, "insert into sync_runs (trigger, status, started_at, source) values ('manual', 'succeeded', now(), 'sync'), ('manual', 'succeeded', now(), 'mock'), ('manual', 'failed', now(), 'sync')");
		await ExecuteAsync(blobs, "insert into activity_fit_blobs (activity_id, sha256, zip_bytes, source) values (1, 'aa', '\\x01'::bytea, 'archive'), (2, 'bb', '\\x02'::bytea, 'mock'), (3, 'cc', '\\x03'::bytea, 'sync')");
		return (main, blobs);
	}

	private string NewTarget()
	{
		var path = Path.Combine(Path.GetTempPath(), "autonomics-tests", $"mock-{Guid.NewGuid():N}");
		Directory.CreateDirectory(path);
		_targets.Add(path);
		return path;
	}
}
