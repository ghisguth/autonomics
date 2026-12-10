using Autonomics.Testing;

using Npgsql;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

/// <summary>The mock-source migrations over real Postgres: up admits <c>mock</c> (the fixture applies it), down removes the mock rows and the columns.</summary>
public sealed class MockSourceMigrationComponentTests(PostgresFixture postgres)
{
	private const string MainMigration = "db/migrations/20261210000100_mock_source.sql";
	private const string BlobMigration = "db/blobs/migrations/20261210000000_blob_source.sql";

	[Fact]
	public async Task UpShouldAdmitMockRowsAndDefaultTheNewColumnsAsync()
	{
		// Arrange
		var main = await postgres.CreateDatabaseAsync();
		var blobs = await postgres.CreateBlobDatabaseAsync();

		// Act
		await ExecuteAsync(main, "INSERT INTO garmin_daily_raw VALUES ('2026-12-06', 'steps', '[]', now(), 'mock')");
		await ExecuteAsync(main, "INSERT INTO garmin_activity_raw VALUES (1, '{}', NULL, '2026-12-06 07:00', now(), 'mock')");
		await ExecuteAsync(main, "INSERT INTO garmin_profile_raw VALUES ('gear', '[]', now(), 'mock')");
		await ExecuteAsync(main, "INSERT INTO sync_runs (trigger, status, started_at) VALUES ('manual', 'succeeded', now())");
		await ExecuteAsync(blobs, "INSERT INTO activity_fit_blobs (activity_id, sha256, zip_bytes) VALUES (1, 'aa', '\\x00')");

		// Assert
		(await ScalarAsync(main, "SELECT source FROM sync_runs")).ShouldBe("sync");
		(await ScalarAsync(blobs, "SELECT source FROM activity_fit_blobs")).ShouldBe("archive");
		await Should.ThrowAsync<PostgresException>(() => ExecuteAsync(main, "INSERT INTO sync_runs (trigger, status, started_at, source) VALUES ('manual', 'succeeded', now(), 'archive')"));
		await Should.ThrowAsync<PostgresException>(() => ExecuteAsync(blobs, "INSERT INTO activity_fit_blobs (activity_id, sha256, zip_bytes, source) VALUES (2, 'bb', '\\x00', 'other')"));
	}

	[Fact]
	public async Task DownShouldDeleteMockRowsAndRestoreTheOldChecksAsync()
	{
		// Arrange
		var main = await postgres.CreateDatabaseAsync();
		var blobs = await postgres.CreateBlobDatabaseAsync();
		await ExecuteAsync(main, "INSERT INTO garmin_daily_raw VALUES ('2026-12-06', 'steps', '[]', now(), 'mock'), ('2026-12-05', 'steps', '[]', now(), 'archive')");
		await ExecuteAsync(main, "INSERT INTO garmin_activity_raw VALUES (1, '{}', NULL, '2026-12-06 07:00', now(), 'mock'), (2, '{}', NULL, '2026-12-06 07:00', now(), 'archive')");
		await ExecuteAsync(main, "INSERT INTO garmin_profile_raw VALUES ('gear', '[]', now(), 'mock'), ('devices', '[]', now(), 'archive')");
		await ExecuteAsync(blobs, "INSERT INTO activity_fit_blobs (activity_id, sha256, zip_bytes, source) VALUES (1, 'aa', '\\x00', 'mock'), (2, 'bb', '\\x00', 'archive')");

		// Act
		await ExecuteAsync(main, DownSection(MainMigration));
		await ExecuteAsync(blobs, DownSection(BlobMigration));

		// Assert
		(await ScalarAsync(main, "SELECT count(*) FROM garmin_daily_raw")).ShouldBe(1L);
		(await ScalarAsync(main, "SELECT count(*) FROM garmin_activity_raw")).ShouldBe(1L);
		(await ScalarAsync(main, "SELECT count(*) FROM garmin_profile_raw")).ShouldBe(1L);
		(await ScalarAsync(blobs, "SELECT count(*) FROM activity_fit_blobs")).ShouldBe(1L);
		(await ScalarAsync(main, "SELECT count(*) FROM information_schema.columns WHERE table_name = 'sync_runs' AND column_name = 'source'")).ShouldBe(0L);
		(await ScalarAsync(blobs, "SELECT count(*) FROM information_schema.columns WHERE table_name = 'activity_fit_blobs' AND column_name = 'source'")).ShouldBe(0L);
		await Should.ThrowAsync<PostgresException>(() => ExecuteAsync(main, "INSERT INTO garmin_daily_raw VALUES ('2026-12-07', 'steps', '[]', now(), 'mock')"));
		await Should.ThrowAsync<PostgresException>(() => ExecuteAsync(main, "INSERT INTO garmin_activity_raw VALUES (3, '{}', NULL, '2026-12-06 07:00', now(), 'mock')"));
		await Should.ThrowAsync<PostgresException>(() => ExecuteAsync(main, "INSERT INTO garmin_profile_raw VALUES ('gear', '[]', now(), 'mock') ON CONFLICT DO NOTHING"));
	}

	private static string DownSection(string relativePath)
	{
		var directory = new DirectoryInfo(AppContext.BaseDirectory);
		while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Autonomics.slnx")))
		{
			directory = directory.Parent;
		}

		var text = File.ReadAllText(Path.Combine(directory!.FullName, relativePath));
		return text[(text.IndexOf("-- migrate:down", StringComparison.Ordinal) + "-- migrate:down".Length)..];
	}

	private static async Task ExecuteAsync(string connection, string sql)
	{
		await using var source = NpgsqlDataSource.Create(connection);
		await using var command = source.CreateCommand(sql);
		await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
	}

	private static async Task<object?> ScalarAsync(string connection, string sql)
	{
		await using var source = NpgsqlDataSource.Create(connection);
		await using var command = source.CreateCommand(sql);
		return await command.ExecuteScalarAsync(TestContext.Current.CancellationToken);
	}
}
