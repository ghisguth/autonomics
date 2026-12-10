namespace Autonomics.Garmin.Tests.Connect;

/// <summary>The committed samples as the mock project copies them into the test output (resources/samples/garmin).</summary>
internal static class GarminSamples
{
	public static string Root { get; } = Path.Combine(AppContext.BaseDirectory, "samples", "garmin");

	public static string Read(string relativePath) => File.ReadAllText(Path.Combine(Root, relativePath));

	public static byte[] ReadBytes(string relativePath) => File.ReadAllBytes(Path.Combine(Root, relativePath));
}
