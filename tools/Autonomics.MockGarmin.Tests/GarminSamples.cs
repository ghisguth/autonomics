namespace Autonomics.MockGarmin.Tests;

/// <summary>The committed samples, read from the repository the way a test reads any fixture (never written).</summary>
internal static class GarminSamples
{
	public const string Day = "2026-12-06";

	public static string Root { get; } = FindRoot();

	public static string MetricsDirectory => Path.Combine(Root, "metrics");

	public static string ReadMetric(string key) => File.ReadAllText(Path.Combine(MetricsDirectory, key, Day + ".json"));

	private static string FindRoot()
	{
		var directory = new DirectoryInfo(AppContext.BaseDirectory);
		while (directory is not null)
		{
			var candidate = Path.Combine(directory.FullName, "resources", "samples", "garmin");
			if (Directory.Exists(candidate))
			{
				return candidate;
			}

			directory = directory.Parent;
		}

		throw new DirectoryNotFoundException("resources/samples/garmin not found above " + AppContext.BaseDirectory);
	}
}
