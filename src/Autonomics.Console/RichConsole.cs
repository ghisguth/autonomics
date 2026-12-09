using System;
using System.IO;

namespace Autonomics.Console;

public class RichConsole : IRichConsole
{
	private readonly TextWriter _writer;

	public RichConsole(TextWriter? writer = null)
	{
		_writer = writer ?? System.Console.Out;
	}

	public int TerminalWidth => TerminalInfo.Width;

	public bool IsTty => TerminalInfo.IsTty;

	public void WriteTitle(string title)
	{
		_writer.WriteLine();
		WriteDivider('─', null, AnsiColor.BrightCyan);
		_writer.WriteLine($" ---- {AnsiColor.Bold}{AnsiColor.BrightWhite}{title}{AnsiColor.Reset} ----");
		WriteDivider('─', null, AnsiColor.BrightCyan);
		_writer.Flush();
	}

	public void WriteDivider(char character = '─', string? leftLabel = null, string? color = null)
	{
		var width = Math.Min(TerminalWidth, 120);
		var col = color ?? AnsiColor.BrightCyan;

		if (!string.IsNullOrEmpty(leftLabel))
		{
			var labelWidth = leftLabel.Length + 4; // "---- LABEL ----"
			var dashCount = width - labelWidth;
			if (dashCount > 0)
			{
				_writer.WriteLine($"{col}---- {leftLabel} {new string(character, Math.Max(0, dashCount))}{AnsiColor.Reset}");
			}
			else
			{
				_writer.WriteLine($"{col}{leftLabel}{AnsiColor.Reset}");
			}
		}
		else
		{
			_writer.WriteLine($"{col}{new string(character, width)}{AnsiColor.Reset}");
		}

		_writer.Flush();
	}

	public void WriteBadge(string badge, string text = "")
	{
		_writer.Write($"{badge} ");
		if (!string.IsNullOrEmpty(text))
		{
			_writer.WriteLine(text);
		}
		else
		{
			_writer.WriteLine();
		}

		_writer.Flush();
	}

	public ProgressAnimation StartSpinner(string label)
	{
		var spinner = new ProgressAnimation(_writer, isTty: IsTty);
		spinner.Start(label);
		return spinner;
	}

	public void StopSpinner(ProgressAnimation spinner, string? finalMessage = null)
	{
		spinner?.Stop(finalMessage);
	}

	public ProgressScope StartProgress(string label, long total)
	{
		var spinner = new ProgressAnimation(_writer, isTty: IsTty);
		if (IsTty)
		{
			spinner.Start(label);
		}

		return new ProgressScope(this, spinner, label, total);
	}

	public void WriteLine(string text = "")
	{
		_writer.WriteLine(text);
		_writer.Flush();
	}

	public void Write(string text)
	{
		_writer.Write(text);
		_writer.Flush();
	}
}
