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
		console.WriteLine("  seed                       Load daily payloads, activity meta, profiles and FitIndex CSVs (default).");
		console.WriteLine("  blobs-seed                 Load activity FIT zips into the blob database (task M0.6; fails until then).");
		console.WriteLine("  sync                       Write the main database back into data/ (task M0.7; fails until then).");
		console.WriteLine("  blobs-sync                 Write the blob database back into data/ (task M0.7; fails until then).");
		console.WriteLine();
		console.WriteLine("Options:");
		console.WriteLine("  --data <path>              The archive root (default: data/ in the repository).");
		console.WriteLine("  --connection <cs>          Postgres connection string (default: AUTONOMICS_POSTGRES[_BLOBS], then local 5440).");
		console.WriteLine("  --dry-run                  Report what would change without writing.");
		console.WriteLine("  --debug, --verbose         Enable debug logging.");
		console.WriteLine("  --help, -h                 Print this usage and exit.");
	}
}
