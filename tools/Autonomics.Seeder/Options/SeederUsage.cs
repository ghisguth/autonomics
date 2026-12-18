using Autonomics.Console;

namespace Autonomics.Seeder.Options;

/// <summary>Prints the seeder's usage.</summary>
public static class SeederUsage
{
	/// <summary>Writes the usage text to the console.</summary>
	public static void Print()
	{
		var console = new RichConsole();
		console.WriteTitle("AUTONOMICS SEEDER");
		console.WriteLine("Loads the data archive (data/) into Postgres and writes it back (docs/infra/DATA.md).");
		console.WriteLine();
		console.WriteLine("Usage: dotnet run --project tools/Autonomics.Seeder -- [command] [options]");
		console.WriteLine();
		console.WriteLine("Commands:");
		console.WriteLine("  seed                       Load daily payloads, activity meta, profiles, FitIndex CSVs, settings, HR zone profiles, workout-type overrides and day tags (default).");
		console.WriteLine("  blobs-seed                 Load activity FIT zips, with their sha256, into the blob database.");
		console.WriteLine("  sync                       Write the main database (settings, HR zone profiles, workout-type overrides and day tags included) back into data/ in the canonical format; removes the profile, override and day-tag files the database no longer holds (a removal against a zero-row table is refused without --force-empty-removal).");
		console.WriteLine("  blobs-sync                 Write the activity FIT zips back into data/ verbatim; never deletes.");
		console.WriteLine("  mock-clean                 Delete the rows the local mock sync wrote (source 'mock', its sync_runs and FIT blobs) from both databases.");
		console.WriteLine();
		console.WriteLine("Options:");
		console.WriteLine("  --data <path>              The archive root (default: data/ in the repository).");
		console.WriteLine("  --connection <cs>          Postgres connection string (default: AUTONOMICS_POSTGRES[_BLOBS], then local 5440).");
		console.WriteLine("  --blobs-connection <cs>    mock-clean only: the blob database (default: AUTONOMICS_POSTGRES_BLOBS, then local 5440).");
		console.WriteLine("  --dry-run                  Report what would change without writing.");
		console.WriteLine("  --force-empty-removal      sync only: remove stale files even when the table holds no rows (an empty-table wipe is refused without it).");
		console.WriteLine("  --debug, --verbose         Enable debug logging.");
		console.WriteLine("  --help, -h                 Print this usage and exit.");
	}
}
