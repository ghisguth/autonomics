namespace Autonomics.ComponentTests;

/// <summary>The committed samples (<c>resources/samples/garmin</c>), copied next to the test binaries.</summary>
internal static class GarminSamples
{
	public static string Path(params string[] parts) => System.IO.Path.Combine([AppContext.BaseDirectory, "Samples", .. parts]);

	public static string Text(params string[] parts) => File.ReadAllText(Path(parts));

	public static byte[] Bytes(params string[] parts) => File.ReadAllBytes(Path(parts));
}
