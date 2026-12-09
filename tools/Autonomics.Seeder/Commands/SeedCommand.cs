using System.IO;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Console;
using Autonomics.Seeder.Data;
using Autonomics.Seeder.Options;

using Microsoft.Extensions.Options;

namespace Autonomics.Seeder.Commands;

/// <summary>
/// <c>seed</c> and <c>blobs-seed</c>. Bootstrap stub: scans the archive and prints what it holds; the database writes
/// arrive with tasks M0.5 (raw import) and M0.6 (blobs).
/// </summary>
public sealed class SeedCommand : ISeederCommand
{
	private readonly IRichConsole _console;
	private readonly IOptions<SeederOptions> _options;

	/// <summary>Initializes a new instance of the <see cref="SeedCommand"/> class.</summary>
	/// <param name="name">The command name (<c>seed</c> or <c>blobs-seed</c>).</param>
	/// <param name="console">The console.</param>
	/// <param name="options">The seeder options.</param>
	public SeedCommand(string name, IRichConsole console, IOptions<SeederOptions> options)
	{
		Name = name;
		_console = console;
		_options = options;
	}

	/// <inheritdoc />
	public string Name { get; }

	/// <inheritdoc />
	public Task<int> ExecuteAsync(CancellationToken cancellationToken)
	{
		var options = _options.Value;
		_console.WriteTitle($"SEEDER · {Name}");
		_console.WriteLine($"Archive:  {options.DataRoot}");
		_console.WriteLine($"Database: {Format.RedactConnectionString(options.ConnectionString)}");
		_console.WriteLine();

		if (!Directory.Exists(options.DataRoot))
		{
			_console.WriteBadge(StatusBadge.Error, $"No archive at '{options.DataRoot}'. Run `make data-import FROM=../FitnessHealth/data` first.");
			return Task.FromResult(1);
		}

		var scan = new ArchiveScanner(_console).Scan(options.DataRoot);
		cancellationToken.ThrowIfCancellationRequested();

		_console.WriteLine();
		_console.WriteLine("┌──────────────────────────────┬──────────┐");
		_console.WriteLine($"│ {AnsiColor.Bold}Kind{AnsiColor.Reset}                         │ {AnsiColor.Bold}Files{AnsiColor.Reset}    │");
		_console.WriteLine("├──────────────────────────────┼──────────┤");
		foreach (var (endpoint, count) in scan.DailyPayloads)
		{
			_console.WriteLine($"│ daily · {endpoint,-20} │ {Format.Count(count),-8} │");
		}

		_console.WriteLine($"│ profile payloads             │ {Format.Count(scan.ProfilePayloads),-8} │");
		_console.WriteLine($"│ activity meta                │ {Format.Count(scan.ActivityMeta),-8} │");
		_console.WriteLine($"│ activity FIT zips            │ {Format.Count(scan.ActivityZips),-8} │");
		_console.WriteLine($"│ FitIndex CSVs                │ {Format.Count(scan.FitIndexCsvs),-8} │");
		_console.WriteLine("└──────────────────────────────┴──────────┘");
		_console.WriteLine($"Total: {Format.Bytes(scan.TotalBytes)}");
		_console.WriteLine();
		_console.WriteBadge(StatusBadge.Warning, "Stub: nothing was written. Database loading arrives with tasks M0.5 and M0.6.");
		return Task.FromResult(0);
	}
}
