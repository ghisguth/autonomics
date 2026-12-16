using Autonomics.Testing;

using Npgsql;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

/// <summary>The blob sha256 migration over real Postgres: up makes the index plain, down makes it unique again.</summary>
public sealed class BlobSha256IndexMigrationComponentTests(PostgresFixture postgres)
{
	private const string Migration = "db/blobs/migrations/20261212000000_blob_sha256_plain_index.sql";
	private const string IndexSql = "SELECT indexdef FROM pg_indexes WHERE indexname = 'activity_fit_blobs_sha256_idx'";

	[Fact]
	public async Task UpShouldAllowTwoRowsWithOneHashAndKeepAPlainIndexAsync()
	{
		// Arrange
		var blobs = await postgres.CreateBlobDatabaseAsync();

		// Act
		await TestSql.ExecuteAsync(blobs, "INSERT INTO activity_fit_blobs (activity_id, sha256, zip_bytes) VALUES (1, 'aa', '\\x00'), (2, 'aa', '\\x00')");

		// Assert
		(await TestSql.ScalarAsync(blobs, "SELECT count(*) FROM activity_fit_blobs WHERE sha256 = 'aa'")).ShouldBe(2L);
		var definition = (string)(await TestSql.ScalarAsync(blobs, IndexSql))!;
		definition.ShouldContain("(sha256)");
		definition.ShouldNotContain("UNIQUE");
	}

	[Fact]
	public async Task DownShouldRestoreTheUniqueIndexAsync()
	{
		// Arrange
		var blobs = await postgres.CreateBlobDatabaseAsync();

		// Act
		await TestSql.ExecuteAsync(blobs, DownSection(Migration));

		// Assert
		((string)(await TestSql.ScalarAsync(blobs, IndexSql))!).ShouldContain("UNIQUE");
		await TestSql.ExecuteAsync(blobs, "INSERT INTO activity_fit_blobs (activity_id, sha256, zip_bytes) VALUES (1, 'aa', '\\x00')");
		await Should.ThrowAsync<PostgresException>(() => TestSql.ExecuteAsync(blobs, "INSERT INTO activity_fit_blobs (activity_id, sha256, zip_bytes) VALUES (2, 'aa', '\\x00')"));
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
}
