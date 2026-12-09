using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Autonomics.Console;

namespace Autonomics.Seeder.Data;

/// <summary>
/// Counts the source files of an archive laid out as in docs/infra/DATA.md, with counted progress. Derived files (the
/// POC's per-activity CSVs) and tokens are never counted.
/// </summary>
public sealed class ArchiveScanner
{
	private readonly IRichConsole _console;

	/// <summary>Initializes a new instance of the <see cref="ArchiveScanner"/> class.</summary>
	/// <param name="console">Where progress is shown.</param>
	public ArchiveScanner(IRichConsole console)
	{
		_console = console;
	}

	/// <summary>Scans <paramref name="dataRoot"/>.</summary>
	/// <param name="dataRoot">The archive root.</param>
	/// <returns>The counts.</returns>
	/// <exception cref="DirectoryNotFoundException">When the archive root does not exist.</exception>
	public ArchiveScan Scan(string dataRoot)
	{
		if (!Directory.Exists(dataRoot))
		{
			throw new DirectoryNotFoundException($"No archive at '{dataRoot}'. Run `make data-import FROM=../FitnessHealth/data` first.");
		}

		long bytes = 0;
		var metrics = Path.Combine(dataRoot, "garmin", "metrics");
		var endpoints = Directory.Exists(metrics) ? Directory.GetDirectories(metrics).OrderBy(d => d, StringComparer.Ordinal).ToArray() : [];
		var daily = new SortedDictionary<string, int>(StringComparer.Ordinal);
		using (var progress = _console.StartProgress("Scanning daily payloads", endpoints.Length))
		{
			foreach (var endpoint in endpoints)
			{
				var files = Directory.GetFiles(endpoint, "*.json");
				daily[Path.GetFileName(endpoint)] = files.Length;
				bytes += files.Sum(f => new FileInfo(f).Length);
				progress.Advance();
			}
		}

		var profiles = Count(metrics, "*.json", ref bytes);
		var activities = Path.Combine(dataRoot, "garmin", "activities");
		var meta = Count(activities, "*_meta.json", ref bytes);
		var zips = Count(activities, "*.zip", ref bytes);
		var fitIndex = Count(Path.Combine(dataRoot, "fitindex"), "*.csv", ref bytes);
		return new ArchiveScan(daily, profiles, meta, zips, fitIndex, bytes);
	}

	private static int Count(string directory, string pattern, ref long bytes)
	{
		if (!Directory.Exists(directory))
		{
			return 0;
		}

		var files = Directory.GetFiles(directory, pattern);
		bytes += files.Sum(f => new FileInfo(f).Length);
		return files.Length;
	}
}
