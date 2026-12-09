using Npgsql;

using Testcontainers.PostgreSql;

using Xunit;

[assembly: AssemblyFixture(typeof(Autonomics.Seeder.ComponentTests.PostgresFixture))]

namespace Autonomics.Seeder.ComponentTests;

/// <summary>
/// One real Postgres per test assembly. The <c>-- migrate:up</c> sections of <c>db/migrations</c> are applied once to a
/// template database; every test gets its own copy, so tests never share rows and never touch the local cluster.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
	private const string Template = "autonomics_template";
	private const string Up = "-- migrate:up";
	private const string Down = "-- migrate:down";

	private PostgreSqlContainer? _container;

	public async ValueTask InitializeAsync()
	{
		_container = new PostgreSqlBuilder("postgres:17").Build();
		await _container.StartAsync(TestContext.Current.CancellationToken);

		await ExecuteAsync("postgres", $"CREATE DATABASE {Template}");
		foreach (var migration in Directory.GetFiles(Path.Combine(FindRepositoryRoot(), "db", "migrations"), "*.sql").Order(StringComparer.Ordinal))
		{
			var text = await File.ReadAllTextAsync(migration, TestContext.Current.CancellationToken);
			var start = text.IndexOf(Up, StringComparison.Ordinal) + Up.Length;
			var end = text.IndexOf(Down, StringComparison.Ordinal);
			await ExecuteAsync(Template, text[start..end]);
		}
	}

	public async ValueTask DisposeAsync()
	{
		if (_container is not null)
		{
			await _container.DisposeAsync();
		}
	}

	/// <summary>Creates a migrated, empty database for one test.</summary>
	/// <returns>Its connection string.</returns>
	public async Task<string> CreateDatabaseAsync()
	{
		var name = $"test_{Guid.NewGuid():N}";
		await ExecuteAsync("postgres", $"CREATE DATABASE {name} TEMPLATE {Template}");
		return ConnectionString(name, pooling: true);
	}

	private static string FindRepositoryRoot()
	{
		var directory = new DirectoryInfo(AppContext.BaseDirectory);
		while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Autonomics.slnx")))
		{
			directory = directory.Parent;
		}

		return directory?.FullName ?? throw new InvalidOperationException("Autonomics.slnx not found above the test binaries.");
	}

	private string ConnectionString(string database, bool pooling) =>
		new NpgsqlConnectionStringBuilder(_container!.GetConnectionString()) { Database = database, Pooling = pooling }.ConnectionString;

	private async Task ExecuteAsync(string database, string sql)
	{
		// No pooling: CREATE DATABASE ... TEMPLATE fails while any connection is open on the template.
		await using var connection = new NpgsqlConnection(ConnectionString(database, pooling: false));
		await connection.OpenAsync(TestContext.Current.CancellationToken);
		await using var command = new NpgsqlCommand(sql, connection);
		await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
	}
}
