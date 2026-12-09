namespace Autonomics.Console;

/// <summary>
/// Renders badges with colored backgrounds.
/// </summary>
public static class StatusBadge
{
	public static string Info => $"{AnsiColor.BgBrightBlue}{AnsiColor.Black}{AnsiColor.Bold}  INFO  {AnsiColor.Reset}";
	public static string Success => $"{AnsiColor.BgBrightGreen}{AnsiColor.Black}{AnsiColor.Bold} SUCCESS {AnsiColor.Reset}";
	public static string Warning => $"{AnsiColor.BgBrightYellow}{AnsiColor.Black}{AnsiColor.Bold} WARNING {AnsiColor.Reset}";
	public static string Error => $"{AnsiColor.BgBrightRed}{AnsiColor.White}{AnsiColor.Bold}  ERROR  {AnsiColor.Reset}";
	public static string DryRun => $"{AnsiColor.BgCyan}{AnsiColor.White}{AnsiColor.Bold} DRY RUN {AnsiColor.Reset}";
	public static string Debug => $"{AnsiColor.BgBlack}{AnsiColor.BrightYellow}{AnsiColor.Bold}  DEBUG  {AnsiColor.Reset}";
	public static string Running => $"{AnsiColor.BgGreen}{AnsiColor.Black}{AnsiColor.Bold} RUNNING {AnsiColor.Reset}";
}
