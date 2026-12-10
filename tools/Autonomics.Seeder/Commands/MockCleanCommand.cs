using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Console;
using Autonomics.Seeder.Options;

using Microsoft.Extensions.Options;

using Npgsql;

namespace Autonomics.Seeder.Commands;

/// <summary>
/// <c>mock-clean</c>: deletes the rows the local mock sync wrote (<c>source = 'mock'</c>) from the three raw Garmin tables, <c>sync_runs</c> and <c>activity_fit_blobs</c>,
/// in one transaction per database. Rows of every other source are never touched. A dry run deletes inside a transaction it rolls back, so its counts are exact.
/// Production never holds a mock row (the app refuses a mock source outside Development), so the command is harmless anywhere; only the make target is local-only.
/// </summary>
internal sealed class MockCleanCommand : ISeederCommand
{
	private static readonly string[] MainTables = ["garmin_daily_raw", "garmin_activity_raw", "garmin_profile_raw", "sync_runs"];
	private static readonly string[] BlobTables = ["activity_fit_blobs"];

	private readonly IRichConsole _console;
	private readonly IOptions<SeederOptions> _options;

	/// <summary>Initializes a new instance of the <see cref="MockCleanCommand"/> class.</summary>
	/// <param name="console">The console.</param>
	/// <param name="options">The seeder options.</param>
	public MockCleanCommand(IRichConsole console, IOptions<SeederOptions> options)
	{
		_console = console;
		_options = options;
	}

	/// <inheritdoc />
	public string Name => "mock-clean";

	/// <inheritdoc />
	public async Task<int> ExecuteAsync(CancellationToken cancellationToken)
	{
		var options = _options.Value;
		_console.WriteTitle($"SEEDER · {Name}");
		_console.WriteLine($"Database: {Format.RedactConnectionString(options.ConnectionString)}");
		_console.WriteLine($"Blobs:    {Format.RedactConnectionString(options.BlobsConnectionString)}");
		_console.WriteLine();

		var results = new List<(string Table, long Before, long Deleted)>();
		results.AddRange(await CleanAsync(options.ConnectionString, MainTables, options.DryRun, cancellationToken).ConfigureAwait(false));
		results.AddRange(await CleanAsync(options.BlobsConnectionString, BlobTables, options.DryRun, cancellationToken).ConfigureAwait(false));

		ResultTable.Print(
			_console,
			["Before", "Deleted", "After"],
			results.Select(r => (r.Table, (IReadOnlyList<string>)[ResultTable.Count(r.Before), ResultTable.Delta(-r.Deleted), ResultTable.Count(r.Before - r.Deleted)])));
		_console.WriteLine();
		if (options.DryRun)
		{
			_console.WriteBadge(StatusBadge.DryRun, "Nothing was deleted.");
		}
		else
		{
			_console.WriteBadge(StatusBadge.Success, $"Deleted {Format.Count(results.Sum(r => r.Deleted))} mock row(s) from {results.Count} tables.");
		}

		return 0;
	}

	private static async Task<List<(string Table, long Before, long Deleted)>> CleanAsync(string connectionString, string[] tables, bool dryRun, CancellationToken cancellationToken)
	{
		var results = new List<(string, long, long)>();
		await using var connection = new NpgsqlConnection(connectionString);
		await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
		await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
		foreach (var table in tables)
		{
			long before;
			await using (var count = new NpgsqlCommand($"SELECT count(*) FROM {table}", connection, transaction))
			{
				before = (long)(await count.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false))!;
			}

			await using var delete = new NpgsqlCommand($"DELETE FROM {table} WHERE source = 'mock'", connection, transaction);
			results.Add((table, before, await delete.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false)));
		}

		if (dryRun)
		{
			await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
		}
		else
		{
			await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
		}

		return results;
	}
}
