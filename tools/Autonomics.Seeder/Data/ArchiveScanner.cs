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

		var layout = new ArchiveLayout(dataRoot);
		long bytes = 0;
		var endpoints = layout.DailyDirectories();
		var daily = new SortedDictionary<string, int>(StringComparer.Ordinal);
		using (var progress = _console.StartProgress("Scanning daily payloads", endpoints.Length))
		{
			foreach (var endpoint in endpoints)
			{
				var files = ArchiveLayout.DailyFiles(endpoint);
				daily[Path.GetFileName(endpoint)] = files.Length;
				bytes += Size(files);
				progress.Advance();
			}
		}

		var profiles = Count(layout.ProfileFiles(), ref bytes);
		var meta = Count(layout.ActivityMetaFiles(), ref bytes);
		var zips = Count(layout.ActivityZipFiles(), ref bytes);
		var fitIndex = Count(layout.FitIndexFiles(), ref bytes);
		return new ArchiveScan(daily, profiles, meta, zips, fitIndex, bytes);
	}

	private static long Size(string[] files) => files.Sum(f => new FileInfo(f).Length);

	private static int Count(string[] files, ref long bytes)
	{
		bytes += Size(files);
		return files.Length;
	}
}
