using Npgsql;

using Xunit;

namespace Autonomics.Testing;

/// <summary>Raw SQL against a postgres connection string, for the harnesses that set up and inspect the database outside EF.</summary>
public static class TestSql
{
	/// <summary>Runs a statement that returns nothing.</summary>
	public static async Task ExecuteAsync(string connection, string sql)
	{
		await using var source = NpgsqlDataSource.Create(connection);
		await using var command = source.CreateCommand(sql);
		await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
	}

	/// <summary>Runs a query and returns its first column of the first row, or null.</summary>
	public static async Task<object?> ScalarAsync(string connection, string sql)
	{
		await using var source = NpgsqlDataSource.Create(connection);
		await using var command = source.CreateCommand(sql);
		return await command.ExecuteScalarAsync(TestContext.Current.CancellationToken);
	}
}
