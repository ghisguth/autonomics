using System;

namespace Autonomics.Console;

/// <summary>
/// Detects terminal capabilities: color support, width, whether it's a TTY.
/// </summary>
public static class TerminalInfo
{
	private static bool? AttyStatusValue;
	private static int? ColorLevelValue;

	public static bool IsTty => AttyStatusValue ??= IsTerminal();
	public static int Width => GetTerminalWidth();
	public static int ColorLevel => ColorLevelValue ??= DetectColorLevel();

	public static bool Supports256Color => ColorLevel >= 2;
	public static bool SupportsTrueColor => ColorLevel >= 3;

	private static bool IsTerminal()
	{
		if (System.Console.IsOutputRedirected)
		{
			return false;
		}

		var term = Environment.GetEnvironmentVariable("TERM");
		if (string.Equals(term, "dumb", StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}

		if (Environment.GetEnvironmentVariable("CI") is "true" or "1")
		{
			return false;
		}

		return true;
	}

	private static int GetTerminalWidth()
	{
		if (!IsTty)
		{
			return 80;
		}

		try
		{
			var width = System.Console.WindowWidth;
			if (width > 0)
			{
				return width;
			}
		}
#pragma warning disable CA1031
		catch
		{
			// Fallback
		}
#pragma warning restore CA1031

		return 80;
	}

	private static int DetectColorLevel()
	{
		if (!IsTty)
		{
			return 0;
		}

		var term = Environment.GetEnvironmentVariable("TERM") ?? string.Empty;
		var colorterm = Environment.GetEnvironmentVariable("COLORTERM") ?? string.Empty;

		if (colorterm is "truecolor" or "24bit" or "true-color")
		{
			return 3;
		}

		if (term.Contains("256", StringComparison.OrdinalIgnoreCase))
		{
			return 2;
		}

		if (term.Contains("color", StringComparison.OrdinalIgnoreCase) || colorterm.Contains("color", StringComparison.OrdinalIgnoreCase))
		{
			return 1;
		}

		return 0;
	}
}
