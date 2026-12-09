using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Console;
using Autonomics.Seeder.Data;
using Autonomics.Seeder.Options;
using Autonomics.Seeder.Seeding;

using Microsoft.Extensions.Options;

using Npgsql;

namespace Autonomics.Seeder.Commands;

/// <summary>
/// <c>seed</c> and <c>blobs-seed</c>: loads the archive into the raw tables it is given, in one
/// transaction, with counted progress and one before/after table. A dry run stages and counts the same way and never merges.
/// </summary>
internal sealed class SeedCommand : ISeederCommand
{
	private const int NameWidth = 21;
	private const int NumberWidth = 10;
	private const int CommandTimeoutSeconds = 600; // the blob table's COPY and merge move over 100 MB, over a port-forward in production

	private readonly IReadOnlyList<ISeedTable> _tables;
	private readonly IRichConsole _console;
	private readonly IOptions<SeederOptions> _options;
	private readonly TimeProvider _time;

	/// <summary>Initializes a new instance of the <see cref="SeedCommand"/> class.</summary>
	/// <param name="name">The command name.</param>
	/// <param name="tables">The tables this command loads.</param>
	/// <param name="console">The console.</param>
	/// <param name="options">The seeder options.</param>
	/// <param name="time">The clock for <c>fetched_at</c>.</param>
	public SeedCommand(string name, IReadOnlyList<ISeedTable> tables, IRichConsole console, IOptions<SeederOptions> options, TimeProvider time)
	{
		Name = name;
		_tables = tables;
		_console = console;
		_options = options;
		_time = time;
	}

	/// <inheritdoc />
	public string Name { get; }

	/// <inheritdoc />
	public async Task<int> ExecuteAsync(CancellationToken cancellationToken)
	{
		var options = _options.Value;
		_console.WriteTitle($"SEEDER · {Name}");
		_console.WriteLine($"Archive:  {options.DataRoot}");
		_console.WriteLine($"Database: {Format.RedactConnectionString(options.ConnectionString)}");
		_console.WriteLine();

		if (!Directory.Exists(options.DataRoot))
		{
			_console.WriteBadge(StatusBadge.Error, $"No archive at '{options.DataRoot}'. Run `make data-import FROM=../FitnessHealth/data` first.");
			return 1;
		}

		var scan = new ArchiveScanner(_console).Scan(options.DataRoot);
		_console.WriteLine($"Archive holds {Format.Count(scan.DailyPayloads.Values.Sum() + scan.ProfilePayloads + scan.ActivityMeta + scan.ActivityZips + scan.FitIndexCsvs)} source files, {Format.Bytes(scan.TotalBytes)}.");
		var layout = new ArchiveLayout(options.DataRoot);
		var listing = layout.List();
		cancellationToken.ThrowIfCancellationRequested();
		if (listing.Problems.Count > 0)
		{
			ReportInvalid($"The archive has {Format.Count(listing.Problems.Count)} file(s) the layout does not know (unknown endpoint directory, name, id or CSV header).", listing.Problems);
			return 1;
		}

		_console.WriteLine();
		IReadOnlyList<SeedTableResult> results;
		try
		{
			results = await SeedAsync(options, layout, listing, cancellationToken).ConfigureAwait(false);
		}
		catch (ArchiveInvalidException ex)
		{
			ReportInvalid(ex.Message, []);
			return 1;
		}

		Print(results);
		_console.WriteLine();
		foreach (var note in _tables.Select(t => t.Note(listing)).OfType<string>())
		{
			_console.WriteBadge(StatusBadge.Info, note);
		}

		if (options.DryRun)
		{
			_console.WriteBadge(StatusBadge.DryRun, "Nothing was written.");
		}
		else
		{
			_console.WriteBadge(StatusBadge.Success, $"Seeded {Format.Count(results.Sum(r => r.Inserted + r.Updated))} row(s) into {results.Count} tables.");
		}

		return 0;
	}

	private static async Task<long> CountAsync(NpgsqlConnection connection, string sql, CancellationToken cancellationToken)
	{
		await using var command = new NpgsqlCommand(sql, connection);
		return (long)(await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false))!;
	}

	private static async Task ExecuteAsync(NpgsqlConnection connection, string sql, DateTimeOffset now, CancellationToken cancellationToken)
	{
		await using var command = new NpgsqlCommand(sql, connection) { CommandTimeout = CommandTimeoutSeconds };
		if (sql.Contains("@now", StringComparison.Ordinal))
		{
			command.Parameters.AddWithValue("now", now);
		}

		await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
	}

	private static string Rule(string left, string middle, string right)
	{
		var number = $"{middle}{new string('─', NumberWidth + 2)}";
		return $"{left}{new string('─', NameWidth + 2)}{number}{number}{number}{number}{number}{right}";
	}

	private static string Bold(string text, int width, bool right) =>
		$"{AnsiColor.Bold}{(right ? text.PadLeft(width) : text.PadRight(width))}{AnsiColor.Reset}";

	private async Task<IReadOnlyList<SeedTableResult>> SeedAsync(SeederOptions options, ArchiveLayout layout, ArchiveListing listing, CancellationToken cancellationToken)
	{
		var now = _time.GetUtcNow();
		await using var connection = new NpgsqlConnection(options.ConnectionString);
		await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
		await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

		var results = new List<SeedTableResult>();
		foreach (var table in _tables)
		{
			results.Add(await SeedTableAsync(connection, table, layout, listing, now, options.DryRun, cancellationToken).ConfigureAwait(false));
		}

		// A dry run staged and counted into temp tables only; its merge never ran, so this commit writes nothing.
		await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

		return results;
	}

	private async Task<SeedTableResult> SeedTableAsync(
		NpgsqlConnection connection,
		ISeedTable table,
		ArchiveLayout layout,
		ArchiveListing listing,
		DateTimeOffset now,
		bool dryRun,
		CancellationToken cancellationToken)
	{
		var before = await CountAsync(connection, table.CountSql, cancellationToken).ConfigureAwait(false);
		await ExecuteAsync(connection, table.StagingSql, now, cancellationToken).ConfigureAwait(false);
		using (var progress = _console.StartProgress($"Staging {table.Name}", table.Total(listing)))
		{
			await table.StageAsync(connection, layout, listing, progress, cancellationToken).ConfigureAwait(false);
		}

		long inserted;
		long updated;
		long unchanged;
		await using (var classify = new NpgsqlCommand(table.ClassifySql, connection) { CommandTimeout = CommandTimeoutSeconds })
		await using (var reader = await classify.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
		{
			await reader.ReadAsync(cancellationToken).ConfigureAwait(false);
			inserted = reader.GetInt64(0);
			updated = reader.GetInt64(1);
			unchanged = reader.GetInt64(2);
		}

		var after = before + inserted;
		if (!dryRun)
		{
			await ExecuteAsync(connection, table.MergeSql, now, cancellationToken).ConfigureAwait(false);
			after = await CountAsync(connection, table.CountSql, cancellationToken).ConfigureAwait(false);
		}

		return new SeedTableResult(table.Name, before, inserted, updated, unchanged, after);
	}

	private void ReportInvalid(string message, IReadOnlyList<string> paths)
	{
		_console.WriteBadge(StatusBadge.Error, $"{message} Nothing was written.");
		foreach (var path in paths)
		{
			_console.WriteLine($"  - {path}");
		}
	}

	private void Print(IReadOnlyList<SeedTableResult> results)
	{
		_console.WriteLine(Rule("┌", "┬", "┐"));
		_console.WriteLine($"│ {Bold("Table", NameWidth, right: false)} │ {Bold("Before", NumberWidth, right: true)} │ {Bold("Inserted", NumberWidth, right: true)} │ {Bold("Updated", NumberWidth, right: true)} │ {Bold("Unchanged", NumberWidth, right: true)} │ {Bold("After", NumberWidth, right: true)} │");
		_console.WriteLine(Rule("├", "┼", "┤"));
		foreach (var r in results)
		{
			var before = Format.Count(r.Before).PadLeft(NumberWidth);
			var unchanged = Format.Count(r.Unchanged).PadLeft(NumberWidth);
			var after = Format.Count(r.After).PadLeft(NumberWidth);
			_console.WriteLine($"│ {r.Table,-NameWidth} │ {before} │ {Format.Delta(r.Inserted, NumberWidth)} │ {Format.Delta(r.Updated, NumberWidth)} │ {unchanged} │ {after} │");
		}

		_console.WriteLine(Rule("└", "┴", "┘"));
	}
}
