using System;
using System.Collections.Generic;
using System.Data;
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
/// <c>sync</c> and <c>blobs-sync</c>: writes the raw tables it is given back into the archive in the canonical file
/// format, one file per row, from one read-only snapshot. A file is rewritten only when its bytes differ, through a
/// temporary file in the same directory. No file is deleted, with one exception: the tables that opt into a removal
/// (today <c>hr_zone_profiles</c>, <c>activity_workout_overrides</c> and <c>day_tags</c>) lose the archive files of rows the
/// database no longer holds, so a profile, override or cleared day deleted through the API does not come back on the next <c>db-seed</c>.
/// That removal is refused when the table holds no rows while the directory does hold files — the wipe would delete the
/// whole archive — unless <c>--force-empty-removal</c> is passed; a refusal prints a warning badge and keeps the exit
/// code 0. A dry run counts the same way and writes (and creates, and removes) nothing.
/// </summary>
internal sealed class SyncCommand : ISeederCommand
{
	private readonly IReadOnlyList<ISyncTable> _tables;
	private readonly IRichConsole _console;
	private readonly IOptions<SeederOptions> _options;

	/// <summary>Initializes a new instance of the <see cref="SyncCommand"/> class.</summary>
	/// <param name="name">The command name.</param>
	/// <param name="tables">The tables this command writes back.</param>
	/// <param name="console">The console.</param>
	/// <param name="options">The seeder options.</param>
	public SyncCommand(string name, IReadOnlyList<ISyncTable> tables, IRichConsole console, IOptions<SeederOptions> options)
	{
		Name = name;
		_tables = tables;
		_console = console;
		_options = options;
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

		var context = new SyncContext(new ArchiveLayout(options.DataRoot));
		await using var connection = new NpgsqlConnection(options.ConnectionString);
		await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
		await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken).ConfigureAwait(false);
		await using (var readOnly = new NpgsqlCommand("SET TRANSACTION READ ONLY", connection, transaction))
		{
			await readOnly.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
		}

		var refused = await FindRefusedAsync(connection, transaction, cancellationToken).ConfigureAwait(false);
		if (refused.Count > 0)
		{
			_console.WriteBadge(StatusBadge.Error, $"{Format.Count(refused.Count)} row(s) would be written under a file name that does not seed back. Nothing was written.");
			foreach (var label in refused)
			{
				_console.WriteLine($"  - {label}");
			}

			return 1;
		}

		var results = new List<SyncTableResult>();
		var refusedRemovals = new List<(string Table, long Candidates)>();
		foreach (var table in _tables)
		{
			results.Add(await SyncTableAsync(connection, transaction, table, context, options.DryRun, options.ForceEmptyRemoval, refusedRemovals, cancellationToken).ConfigureAwait(false));
		}

		ResultTable.Print(
			_console,
			["Rows", "Written", "Unchanged", "Removed"],
			results.Select(r => (r.Table, (IReadOnlyList<string>)[ResultTable.Count(r.Rows), ResultTable.Delta(r.Written), ResultTable.Count(r.Unchanged), ResultTable.Count(r.Removed)])));
		_console.WriteLine();
		foreach (var (tableName, candidates) in refusedRemovals)
		{
			_console.WriteBadge(StatusBadge.Warning, $"Refused to remove {Format.Count(candidates)} archive file(s) of {tableName}: the table holds no rows, so the removal would delete every file. Pass --force-empty-removal to remove them anyway.");
		}

		if (options.DryRun)
		{
			_console.WriteBadge(StatusBadge.DryRun, "Nothing was written.");
		}
		else
		{
			var removed = results.Sum(r => r.Removed);
			var removedText = removed > 0 ? $", removed {Format.Count(removed)} file(s)" : string.Empty;
			_console.WriteBadge(StatusBadge.Success, $"Wrote {Format.Count(results.Sum(r => r.Written))} file(s){removedText} from {results.Count} tables.");
		}

		return 0;
	}

	private static async Task<long> CountAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, string sql, CancellationToken cancellationToken)
	{
		await using var command = new NpgsqlCommand(sql, connection, transaction);
		return (long)(await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false))!;
	}

	private static async Task<(long Removed, long RefusedEmpty)> RemoveStaleFilesAsync(string directory, string heldFileNamesSql, Func<string, bool> removableName, NpgsqlConnection connection, NpgsqlTransaction transaction, bool dryRun, bool forceEmptyRemoval, CancellationToken cancellationToken)
	{
		var held = new HashSet<string>(StringComparer.Ordinal);
		await using var command = new NpgsqlCommand(heldFileNamesSql, connection, transaction);
		await using (var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
		{
			while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
			{
				held.Add(reader.GetString(0));
			}
		}

		if (!Directory.Exists(directory))
		{
			return (0, 0);
		}

		var stale = new List<string>();
		foreach (var file in Directory.GetFiles(directory, "*.json").Order(StringComparer.Ordinal))
		{
			var name = Path.GetFileName(file);
			if (held.Contains(name) || !removableName(name))
			{
				continue;
			}

			stale.Add(file);
		}

		if (stale.Count > 0 && held.Count == 0 && !forceEmptyRemoval)
		{
			return (0, stale.Count);
		}

		if (!dryRun)
		{
			foreach (var file in stale)
			{
				File.Delete(file);
			}
		}

		return (stale.Count, 0);
	}

	private static async Task<bool> WriteIfChangedAsync(SyncFile file, bool dryRun, CancellationToken cancellationToken)
	{
		if (File.Exists(file.Path) && new FileInfo(file.Path).Length == file.Bytes.Length
			&& (await File.ReadAllBytesAsync(file.Path, cancellationToken).ConfigureAwait(false)).AsSpan().SequenceEqual(file.Bytes))
		{
			return false;
		}

		if (dryRun)
		{
			return true;
		}

		var directory = Path.GetDirectoryName(file.Path)!;
		Directory.CreateDirectory(directory);
		var temporary = Path.Combine(directory, $".{Path.GetFileName(file.Path)}.{Guid.NewGuid():N}.tmp");
		try
		{
			await File.WriteAllBytesAsync(temporary, file.Bytes, cancellationToken).ConfigureAwait(false);
			File.Move(temporary, file.Path, overwrite: true);
		}
		finally
		{
			File.Delete(temporary);
		}

		return true;
	}

	private async Task<List<string>> FindRefusedAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, CancellationToken cancellationToken)
	{
		var refused = new List<string>();
		foreach (var sql in _tables.Select(t => t.RefusalSql).OfType<string>())
		{
			await using var command = new NpgsqlCommand(sql, connection, transaction);
			await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
			while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
			{
				refused.Add(reader.GetString(0));
			}
		}

		return refused;
	}

	private async Task<SyncTableResult> SyncTableAsync(
		NpgsqlConnection connection,
		NpgsqlTransaction transaction,
		ISyncTable table,
		SyncContext context,
		bool dryRun,
		bool forceEmptyRemoval,
		List<(string Table, long Candidates)> refusedRemovals,
		CancellationToken cancellationToken)
	{
		var total = await CountAsync(connection, transaction, table.CountSql, cancellationToken).ConfigureAwait(false);
		long written = 0;
		long unchanged = 0;
		using (var progress = _console.StartProgress($"Writing {table.Name}", total))
		{
			await using var command = new NpgsqlCommand(table.RowsSql, connection, transaction) { CommandTimeout = 600 };
			await using var reader = await command.ExecuteReaderAsync(table.Behavior, cancellationToken).ConfigureAwait(false);
			while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
			{
				var file = await table.ReadAsync(reader, context, cancellationToken).ConfigureAwait(false);
				if (!file.AlreadyHeld && await WriteIfChangedAsync(file, dryRun, cancellationToken).ConfigureAwait(false))
				{
					written++;
				}
				else
				{
					unchanged++;
				}

				progress.Advance();
			}
		}

		long removed = 0;
		if (table.Removal(context.Layout) is { } removal)
		{
			var (tableRemoved, refusedEmpty) = await RemoveStaleFilesAsync(removal.Directory, removal.HeldFileNamesSql, removal.RemovableName, connection, transaction, dryRun, forceEmptyRemoval, cancellationToken).ConfigureAwait(false);
			removed = tableRemoved;
			if (refusedEmpty > 0)
			{
				refusedRemovals.Add((table.Name, refusedEmpty));
			}
		}

		return new SyncTableResult(table.Name, total, written, unchanged, removed);
	}
}
