namespace Autonomics.GarminProbe.Hosting;

/// <summary>The command line: <c>login</c> or <c>refresh &lt;tokens.json&gt;</c>.</summary>
/// <param name="Mode">The mode, or null when the arguments are invalid.</param>
/// <param name="TokensPath">The token file of the refresh mode.</param>
public sealed record ProbeCommandLine(string? Mode, string? TokensPath)
{
	public const string Usage = "usage: garmin-probe login | garmin-probe refresh <tokens.json>";

	public static ProbeCommandLine Parse(IReadOnlyList<string> args)
	{
		ArgumentNullException.ThrowIfNull(args);
		if (args is ["login"])
		{
			return new ProbeCommandLine("login", null);
		}

		if (args is ["refresh", var path] && !string.IsNullOrWhiteSpace(path))
		{
			return new ProbeCommandLine("refresh", path);
		}

		return new ProbeCommandLine(null, null);
	}
}
