using Microsoft.Extensions.Logging;

namespace Autonomics.ComponentTests;

/// <summary>Keeps every formatted message and exception text any logger of the host wrote, so a test can search what reached the logs.</summary>
internal sealed class ListLoggerProvider : ILoggerProvider
{
	private readonly Lock _lock = new();
	private readonly List<string> _lines = [];

	public IReadOnlyList<string> Lines
	{
		get
		{
			lock (_lock)
			{
				return [.. _lines];
			}
		}
	}

	public ILogger CreateLogger(string categoryName) => new ListLogger(this, categoryName);

	public void Dispose()
	{
	}

	private void Add(string line)
	{
		lock (_lock)
		{
			_lines.Add(line);
		}
	}

	private sealed class ListLogger(ListLoggerProvider owner, string category) : ILogger
	{
		public IDisposable? BeginScope<TState>(TState state)
			where TState : notnull => null;

		public bool IsEnabled(LogLevel logLevel) => true;

		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
		{
			ArgumentNullException.ThrowIfNull(formatter);
			owner.Add($"{logLevel} {category}: {formatter(state, exception)} {exception}");
		}
	}
}
