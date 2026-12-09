namespace Autonomics.Console;

/// <summary>
/// ANSI color code definitions and helper methods for styling console output.
/// </summary>
public static class AnsiColor
{
	public const string Reset = "\u001b[0m";
	public const string Bold = "\u001b[1m";
	public const string Dim = "\u001b[2m";
	public const string Underline = "\u001b[4m";

	// Foreground colors (Basic 16-color)
	public const string Black = "\u001b[30m";
	public const string Red = "\u001b[31m";
	public const string Green = "\u001b[32m";
	public const string Yellow = "\u001b[33m";
	public const string Blue = "\u001b[34m";
	public const string Magenta = "\u001b[35m";
	public const string Cyan = "\u001b[36m";
	public const string White = "\u001b[37m";

	// Bright Foreground colors
	public const string BrightBlack = "\u001b[90m";
	public const string BrightRed = "\u001b[91m";
	public const string BrightGreen = "\u001b[92m";
	public const string BrightYellow = "\u001b[93m";
	public const string BrightBlue = "\u001b[94m";
	public const string BrightMagenta = "\u001b[95m";
	public const string BrightCyan = "\u001b[96m";
	public const string BrightWhite = "\u001b[97m";

	// Background colors
	public const string BgBlack = "\u001b[40m";
	public const string BgRed = "\u001b[41m";
	public const string BgGreen = "\u001b[42m";
	public const string BgYellow = "\u001b[43m";
	public const string BgBlue = "\u001b[44m";
	public const string BgMagenta = "\u001b[45m";
	public const string BgCyan = "\u001b[46m";
	public const string BgWhite = "\u001b[47m";

	// Bright Background colors
	public const string BgBrightBlack = "\u001b[100m";
	public const string BgBrightRed = "\u001b[101m";
	public const string BgBrightGreen = "\u001b[102m";
	public const string BgBrightYellow = "\u001b[103m";
	public const string BgBrightBlue = "\u001b[104m";
	public const string BgBrightMagenta = "\u001b[105m";
	public const string BgBrightCyan = "\u001b[106m";
	public const string BgBrightWhite = "\u001b[107m";

	// Semantic definitions
	public static string Success => TerminalInfo.ColorLevel >= 2 ? Fg256(40) : Green;

	public static string Warning => TerminalInfo.ColorLevel >= 2 ? Fg256(214) : Yellow;

	public static string Danger => TerminalInfo.ColorLevel >= 2 ? Fg256(203) : Red;

	public static string Info => TerminalInfo.ColorLevel >= 2 ? Fg256(39) : Cyan;

	// Extended 256-color support
	public static string Fg256(byte color) => $"\u001b[38;5;{color}m";

	public static string Bg256(byte color) => $"\u001b[48;5;{color}m";

	// True-color (RGB) support
	public static string FgRgb(byte r, byte g, byte b) => $"\u001b[38;2;{r};{g};{b}m";

	public static string BgRgb(byte r, byte g, byte b) => $"\u001b[48;2;{r};{g};{b}m";
}
