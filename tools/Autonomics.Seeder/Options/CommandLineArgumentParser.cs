using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Autonomics.Seeder.Options;

/// <summary>Turns the seeder's command line into configuration keys under <see cref="SeederOptions.SectionName"/>.</summary>
public static class CommandLineArgumentParser
{
	/// <summary>The local main database (Rancher Desktop Postgres on port 5440). The password comes from PGPASSWORD, which the make targets set from the cluster Secret.</summary>
	public const string DefaultMainConnection = "Host=localhost;Port=5440;Database=autonomics;Username=postgres";

	/// <summary>The local blob database (the password comes from PGPASSWORD too).</summary>
	public const string DefaultBlobsConnection = "Host=localhost;Port=5440;Database=autonomics-blobs;Username=postgres";

	/// <summary>Parses the arguments.</summary>
	/// <param name="args">The command line.</param>
	/// <returns>Configuration keys and values.</returns>
	public static Dictionary<string, string?> Parse(string[] args)
	{
		ArgumentNullException.ThrowIfNull(args);

		var command = args.Length > 0 && !args[0].StartsWith("--", StringComparison.Ordinal) ? args[0] : "seed";
		var blobs = command.StartsWith("blobs", StringComparison.Ordinal);
		var connection = GetArgument(args, "--connection")
			?? Environment.GetEnvironmentVariable(blobs ? "AUTONOMICS_POSTGRES_BLOBS" : "AUTONOMICS_POSTGRES")
			?? (blobs ? DefaultBlobsConnection : DefaultMainConnection);

		return new Dictionary<string, string?>
		{
			["Seeder:Command"] = command,
			["Seeder:DataRoot"] = GetArgument(args, "--data") ?? FindDataRoot(Directory.GetCurrentDirectory()),
			["Seeder:ConnectionString"] = connection,
			["Seeder:BlobsConnectionString"] = GetArgument(args, "--blobs-connection") ?? (blobs ? connection : Environment.GetEnvironmentVariable("AUTONOMICS_POSTGRES_BLOBS") ?? DefaultBlobsConnection),
			["Seeder:DryRun"] = HasFlag(args, "--dry-run").ToString(CultureInfo.InvariantCulture),
			["Seeder:ForceEmptyRemoval"] = HasFlag(args, "--force-empty-removal").ToString(CultureInfo.InvariantCulture),
			["Seeder:Debug"] = (HasFlag(args, "--debug") || HasFlag(args, "--verbose")).ToString(CultureInfo.InvariantCulture),
		};
	}

	/// <summary>Returns the value after <paramref name="flag"/>, or <see langword="null"/>.</summary>
	/// <param name="args">The command line.</param>
	/// <param name="flag">The flag, e.g. <c>--data</c>.</param>
	/// <returns>The value.</returns>
	public static string? GetArgument(string[] args, string flag)
	{
		ArgumentNullException.ThrowIfNull(args);
		for (var i = 0; i < args.Length - 1; i++)
		{
			if (string.Equals(args[i], flag, StringComparison.Ordinal))
			{
				return args[i + 1];
			}
		}

		return null;
	}

	/// <summary>Finds <c>data/</c> next to the repository's <c>Autonomics.slnx</c>, walking up from <paramref name="start"/>.</summary>
	/// <param name="start">The directory to start from.</param>
	/// <returns>The data root; <c>data</c> relative to <paramref name="start"/> when no repository is found.</returns>
	public static string FindDataRoot(string start)
	{
		var directory = new DirectoryInfo(start);
		while (directory is not null)
		{
			if (File.Exists(Path.Combine(directory.FullName, "Autonomics.slnx")))
			{
				return Path.Combine(directory.FullName, "data");
			}

			directory = directory.Parent;
		}

		return Path.Combine(start, "data");
	}

	private static bool HasFlag(string[] args, string flag) =>
		Array.Exists(args, a => string.Equals(a, flag, StringComparison.OrdinalIgnoreCase));
}
