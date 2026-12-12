using System.Data.Common;
using System.Security.Cryptography;

using Autonomics.Storage;
using Autonomics.Testing;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Npgsql;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

/// <summary>The FIT blob store over the real blob database: first blob kept, identical bytes allowed across activities, a lost insert race returns the winner's hash.</summary>
public sealed class ActivityFitBlobStoreComponentTests(PostgresFixture postgres)
{
	// passes-at-base: pins the existing keep-the-first behaviour on a real blob database; the red tests are the race and identical-bytes ones below
	[Fact]
	public async Task AddAsyncShouldKeepTheFirstBlobAsync()
	{
		// Arrange
		var connection = await postgres.CreateBlobDatabaseAsync();
		await using var provider = BuildProvider(connection);
		var store = CreateStore(provider);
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
	public async Task AddAsyncShouldStoreTwoActivitiesWithIdenticalBytesAsync()
	{
		// Arrange
		var connection = await postgres.CreateBlobDatabaseAsync();
		await using var provider = BuildProvider(connection);
		var store = CreateStore(provider);
		var token = TestContext.Current.CancellationToken;
		byte[] zip = [4, 5, 6];

		// Act
		var first = await store.AddAsync(1, zip, token);
		var second = await store.AddAsync(2, zip, token);

		// Assert
		second.ShouldBe(first);
		(await ScalarAsync(connection, "SELECT count(*) FROM activity_fit_blobs")).ShouldBe(2L);
		(await store.GetSha256Async(1, token)).ShouldBe(first);
		(await store.GetSha256Async(2, token)).ShouldBe(first);
	}

	[Fact]
	public async Task AddAsyncShouldReturnTheStoredHashWhenAnotherWriterInsertedFirstAsync()
	{
		// Arrange
		var connection = await postgres.CreateBlobDatabaseAsync();
		var interceptor = new CompetingInsertInterceptor(connection, 7, "INSERT INTO activity_fit_blobs (activity_id, sha256, zip_bytes) VALUES (7, 'winner', '\\x09') ON CONFLICT DO NOTHING");
		await using var provider = BuildProvider(connection, interceptor);
		var store = CreateStore(provider);
		var token = TestContext.Current.CancellationToken;

		// Act
		var returned = await store.AddAsync(7, [1, 2, 3], token);

		// Assert
		interceptor.Fired.ShouldBeTrue();
		returned.ShouldBe("winner");
		(await store.GetSha256Async(7, token)).ShouldBe("winner");
		(await ScalarAsync(connection, "SELECT count(*) FROM activity_fit_blobs")).ShouldBe(1L);
	}

	private static ServiceProvider BuildProvider(string connection, IInterceptor? interceptor = null)
	{
		var services = new ServiceCollection();
		services.AddDbContextFactory<BlobDbContext>(options =>
		{
			options.UseNpgsql(connection);
			if (interceptor is not null)
			{
				options.AddInterceptors(interceptor);
			}
		});
		return services.BuildServiceProvider();
	}

	private static ActivityFitBlobStore CreateStore(ServiceProvider provider) =>
		new(provider.GetRequiredService<IDbContextFactory<BlobDbContext>>(), new FakeTimeProvider(), Microsoft.Extensions.Options.Options.Create(new SyncSourceOptions { Source = "sync" }));

	private static async Task<object?> ScalarAsync(string connection, string sql)
	{
		await using var source = NpgsqlDataSource.Create(connection);
		await using var command = source.CreateCommand(sql);
		return await command.ExecuteScalarAsync(TestContext.Current.CancellationToken);
	}

	/// <summary>Runs a competing statement over another connection right before the store's first INSERT: a deterministic lost race.</summary>
	private sealed class CompetingInsertInterceptor(string connection, long activityId, string sql) : DbCommandInterceptor
	{
		public bool Fired { get; private set; }

		public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
		{
			await CompeteAsync(command, cancellationToken).ConfigureAwait(false);
			return result;
		}

		public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
		{
			await CompeteAsync(command, cancellationToken).ConfigureAwait(false);
			return result;
		}

		private async Task CompeteAsync(DbCommand command, CancellationToken cancellationToken)
		{
			if (Fired || !command.CommandText.TrimStart().StartsWith("INSERT", StringComparison.OrdinalIgnoreCase))
			{
				return;
			}

			Fired = true;
			await using var source = NpgsqlDataSource.Create(connection);
			await using var competing = source.CreateCommand(sql);
			(await competing.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false)).ShouldBe(1, $"competing insert for {activityId}");
		}
	}
}
