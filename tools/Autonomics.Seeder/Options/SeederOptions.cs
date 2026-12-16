namespace Autonomics.Seeder.Options;

/// <summary>The seeder's options, bound from the command line (<see cref="CommandLineArgumentParser"/>).</summary>
public sealed class SeederOptions
{
	/// <summary>The configuration section.</summary>
	public const string SectionName = "Seeder";

	/// <summary>Gets or sets the command (<c>seed</c>, <c>blobs-seed</c>, <c>sync</c>, <c>blobs-sync</c>, <c>mock-clean</c>).</summary>
	public string Command { get; set; } = "seed";

	/// <summary>Gets or sets the archive root (the repository's <c>data/</c> by default).</summary>
	public string DataRoot { get; set; } = string.Empty;

	/// <summary>Gets or sets the Postgres connection string.</summary>
	public string ConnectionString { get; set; } = string.Empty;

	/// <summary>Gets or sets the blob database connection string, for the one command (<c>mock-clean</c>) that works on both databases.</summary>
	public string BlobsConnectionString { get; set; } = string.Empty;

	/// <summary>Gets or sets a value indicating whether nothing is written.</summary>
	public bool DryRun { get; set; }

	/// <summary>Gets or sets a value indicating whether stale-file removals run even when the table holds no rows, which would otherwise delete the whole archive.</summary>
	public bool ForceEmptyRemoval { get; set; }

	/// <summary>Gets or sets a value indicating whether debug logging is on.</summary>
	public bool Debug { get; set; }
}
