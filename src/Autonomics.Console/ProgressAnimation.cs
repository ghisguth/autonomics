using System;
using System.IO;
using System.Threading;

namespace Autonomics.Console;

/// <summary>
/// Handles spinner animations in the console using a background thread.
/// </summary>
public sealed class ProgressAnimation : IDisposable
{
	private static readonly string[] DefaultSpinner = ["⠋", "⠙", "⠹", "⠸", "⠼", "⠴", "⠦", "⠧", "⠇", "⠏"];

	private readonly TextWriter _writer;
	private readonly string[] _frames;
	private readonly double _intervalMs;
	private readonly bool _isTty;
	private readonly Lock _lock = new();

	private Thread? _thread;
	private bool _running;
	private string _label = string.Empty;
	private int _frameIndex;
	private bool _disposed;

	public ProgressAnimation(TextWriter? writer = null, string[]? frames = null, double intervalMs = 80, bool? isTty = null)
	{
		_writer = writer ?? System.Console.Out;
		_frames = frames ?? DefaultSpinner;
		_intervalMs = intervalMs;
		_isTty = isTty ?? TerminalInfo.IsTty;
	}

	public void Start(string initialLabel)
	{
		if (!_isTty)
		{
			lock (_lock)
			{
				_label = initialLabel;
			}

			if (!string.IsNullOrEmpty(initialLabel))
			{
				_writer.WriteLine(initialLabel);
				_writer.Flush();
			}

			return;
		}

		lock (_lock)
		{
			if (_thread != null)
			{
				return;
			}

			_label = initialLabel;
			_running = true;

			_thread = new Thread(SpinLoop)
			{
				IsBackground = true,
				Name = "ConsoleSpinner"
			};
			_thread.Start();
		}
	}

	public void UpdateLabel(string newLabel)
	{
		if (!_isTty)
		{
			lock (_lock)
			{
				if (_label != newLabel)
				{
					_label = newLabel;
					_writer.WriteLine(newLabel);
					_writer.Flush();
				}
			}

			return;
		}

		lock (_lock)
		{
			_label = newLabel;
		}
	}

	public void Stop(string? finalMessage = null)
	{
		Thread? threadToJoin = null;

		lock (_lock)
		{
			if (_running)
			{
				_running = false;
				threadToJoin = _thread;
				_thread = null;
			}
		}

		threadToJoin?.Join();

		if (_isTty)
		{
			// Clear the line
			_writer.Write($"\r{new string(' ', Math.Max(80, TerminalInfo.Width))}\r");
			if (!string.IsNullOrEmpty(finalMessage))
			{
				_writer.WriteLine(finalMessage);
			}

			_writer.Flush();
		}
		else if (!string.IsNullOrEmpty(finalMessage))
		{
			_writer.WriteLine(finalMessage);
			_writer.Flush();
		}
	}

	public void Dispose()
	{
		if (_disposed)
		{
			return;
		}

		Stop();
		_disposed = true;
	}

	private void SpinLoop()
	{
		while (true)
		{
			string currentLabel;
			bool isRunning;

			lock (_lock)
			{
				currentLabel = _label;
				isRunning = _running;
			}

			if (!isRunning)
			{
				break;
			}

			var frame = _frames[_frameIndex % _frames.Length];
			_frameIndex++;

			_writer.Write($"\r{AnsiColor.BrightCyan}{frame}{AnsiColor.Reset} {currentLabel}\u001b[K");
			_writer.Flush();

			try
			{
				Thread.Sleep((int)_intervalMs);
			}
#pragma warning disable CA1031
			catch
			{
				break;
			}
#pragma warning restore CA1031
		}
	}
}
