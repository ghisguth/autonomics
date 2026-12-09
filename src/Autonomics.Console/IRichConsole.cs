namespace Autonomics.Console;

public interface IRichConsole
{
	int TerminalWidth { get; }

	bool IsTty { get; }

	void WriteTitle(string title);

	void WriteDivider(char character = '─', string? leftLabel = null, string? color = null);

	void WriteBadge(string badge, string text = "");

	ProgressAnimation StartSpinner(string label);

	void StopSpinner(ProgressAnimation spinner, string? finalMessage = null);

	ProgressScope StartProgress(string label, long total);

	void WriteLine(string text = "");

	void Write(string text);
}
