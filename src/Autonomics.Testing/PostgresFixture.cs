using Npgsql;

using Testcontainers.PostgreSql;

using Xunit;

namespace Autonomics.Testing;

/// <summary>
/// One real Postgres per test assembly (the test assembly registers it with <c>[assembly: AssemblyFixture(typeof(PostgresFixture))]</c>). The <c>-- migrate:up</c> sections of <c>db/migrations</c> and
/// <c>db/blobs/migrations</c> are applied once to two template databases; every test gets its own copies, so tests
/// never share rows and never touch the local cluster.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
	private const string Template = "autonomics_template";
	private const string BlobTemplate = "autonomics_blobs_template";
	private const string Up = "-- migrate:up";
	private const string Down = "-- migrate:down";

	private PostgreSqlContainer? _container;

	public async ValueTask InitializeAsync()
	{
		// The suite's parallel Postgres tests peak near the server's default 100 backends; the ceiling leaves headroom (M6.13).
		_container = new PostgreSqlBuilder("postgres:17").WithCommand("-cmax_connections=300").Build();
		await _container.StartAsync(TestContext.Current.CancellationToken);

		await MigrateTemplateAsync(Template, Path.Combine("db", "migrations"));
		await MigrateTemplateAsync(BlobTemplate, Path.Combine("db", "blobs", "migrations"));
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
	public Task<string> CreateDatabaseAsync() => CreateFromAsync(Template);

	/// <summary>Creates a migrated, empty blob database for one test.</summary>
	/// <returns>Its connection string.</returns>
	public Task<string> CreateBlobDatabaseAsync() => CreateFromAsync(BlobTemplate);

	private static string FindRepositoryRoot()
	{
		var directory = new DirectoryInfo(AppContext.BaseDirectory);
		while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Autonomics.slnx")))
		{
			directory = directory.Parent;
		}

		return directory?.FullName ?? throw new InvalidOperationException("Autonomics.slnx not found above the test binaries.");
	}

	private async Task<string> CreateFromAsync(string template)
	{
		var name = $"test_{Guid.NewGuid():N}";
		await ExecuteAsync("postgres", $"CREATE DATABASE {name} TEMPLATE {template}");
		return ConnectionString(name, pooling: true);
	}

	private async Task MigrateTemplateAsync(string template, string migrations)
	{
		await ExecuteAsync("postgres", $"CREATE DATABASE {template}");
		foreach (var migration in Directory.GetFiles(Path.Combine(FindRepositoryRoot(), migrations), "*.sql").Order(StringComparer.Ordinal))
		{
			var text = await File.ReadAllTextAsync(migration, TestContext.Current.CancellationToken);
			var start = text.IndexOf(Up, StringComparison.Ordinal) + Up.Length;
			var end = text.IndexOf(Down, StringComparison.Ordinal);
			await ExecuteAsync(template, text[start..end]);
		}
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
