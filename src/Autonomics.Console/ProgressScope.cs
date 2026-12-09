using System;
using System.Threading;

namespace Autonomics.Console;

public sealed class ProgressScope : IDisposable
{
	private readonly IRichConsole _console;
	private readonly ProgressAnimation _animation;
	private readonly string _label;
	private readonly long _total;
	private readonly TimeProvider _timeProvider;
	private readonly long _startTimestamp;
	private readonly int _digitWidth;
	private readonly Lock _throttleLock = new();
	private long _current;
	private bool _disposed;
	private long _lastReportedCurrent;
	private TimeSpan _lastReportedTime;

	private string? _detail;

	public ProgressScope(IRichConsole console, ProgressAnimation animation, string label, long total, TimeProvider? timeProvider = null)
	{
		_console = console;
		_animation = animation;
		_label = label;
		_total = total;
		_timeProvider = timeProvider ?? TimeProvider.System;
		_digitWidth = total.ToString(System.Globalization.CultureInfo.InvariantCulture).Length;
		if (_digitWidth < 1)
		{
			_digitWidth = 1;
		}

		_startTimestamp = _timeProvider.GetTimestamp();

		// Report initial state
		ReportProgress();
	}

	public void Advance(long delta = 1)
	{
		if (_disposed)
		{
			return;
		}

		var current = Interlocked.Add(ref _current, delta);

		// Throttle non-TTY updates: every 5% or 120s
		if (!_console.IsTty)
		{
			lock (_throttleLock)
			{
				if (current < _total)
				{
					var pctChange = (current - _lastReportedCurrent) * 100.0 / _total;
					var timeChange = _timeProvider.GetElapsedTime(_startTimestamp) - _lastReportedTime;
					if (pctChange < 5.0 && timeChange.TotalSeconds < 120.0)
					{
						return;
					}
				}

				_lastReportedCurrent = current;
				_lastReportedTime = _timeProvider.GetElapsedTime(_startTimestamp);

				ReportProgress();
			}
		}
		else
		{
			ReportProgress();
		}
	}

	public void SetDetail(string? detail)
	{
		_detail = detail;
	}

	public void Complete(string? finalMessage = null)
	{
		if (_disposed)
		{
			return;
		}

		ReportProgress();
		_animation.Stop(finalMessage);
		_disposed = true;
	}

	public void Dispose()
	{
		Complete();
	}

	private void ReportProgress()
	{
		var current = Interlocked.Read(ref _current);
		if (current > _total)
		{
			current = _total;
		}

		var pct = _total > 0 ? (int)(current * 100.0 / _total) : 100;
		var elapsed = _timeProvider.GetElapsedTime(_startTimestamp);
		var bar = Format.ProgressBar(current, _total, 20);

		string statsStr;
		if (current == 0 || elapsed.TotalSeconds < 0.5)
		{
			statsStr = "[00:00<?, ?it/s]";
		}
		else
		{
			var rate = current / elapsed.TotalSeconds;
			var remainingItems = _total - current;
			var remainingSeconds = rate > 0 ? remainingItems / rate : 0;
			var eta = TimeSpan.FromSeconds(remainingSeconds);

			statsStr = Format.TqdmStats(elapsed, eta, rate, "it");
		}

		var countStr = current.ToString(System.Globalization.CultureInfo.InvariantCulture).PadLeft(_digitWidth, '0');
		var totalStr = _total.ToString(System.Globalization.CultureInfo.InvariantCulture);

		var detailStr = string.IsNullOrEmpty(_detail) ? string.Empty : $" · {_detail}";
		var label = $"{_label}: {pct,3}%{bar} [{countStr}/{totalStr}]{detailStr} {statsStr}";

		_animation.UpdateLabel(label);
	}
}
