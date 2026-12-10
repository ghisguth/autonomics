using Microsoft.Extensions.Logging;

namespace Autonomics.ComponentTests;

/// <summary>Keeps every formatted message and exception text any logger of the host wrote, so a test can search what reached the logs.</summary>
internal sealed class ListLoggerProvider : ILoggerProvider
{
	private readonly Lock _lock = new();
	private readonly List<string> _lines = [];
	private readonly List<string> _structured = [];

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

	/// <summary>Gets the structured side of every entry: the rendered state and its name/value pairs, and the same for every scope that was opened.</summary>
	public IReadOnlyList<string> StateAndScopes
	{
		get
		{
			lock (_lock)
			{
				return [.. _structured];
			}
		}
	}

	public ILogger CreateLogger(string categoryName) => new ListLogger(this, categoryName);

	public void Dispose()
	{
	}

	private static IEnumerable<string> Flatten<TState>(TState state)
	{
		yield return $"{state}";
		if (state is IEnumerable<KeyValuePair<string, object?>> pairs)
		{
			foreach (var pair in pairs)
			{
				yield return $"{pair.Key}={pair.Value}";
			}
		}
	}

	private void Add(string line)
	{
		lock (_lock)
		{
			_lines.Add(line);
		}
	}

	private void AddStructured(IEnumerable<string> values)
	{
		lock (_lock)
		{
			_structured.AddRange(values);
		}
	}

	private sealed class ListLogger(ListLoggerProvider owner, string category) : ILogger
	{
		public IDisposable? BeginScope<TState>(TState state)
			where TState : notnull
		{
			owner.AddStructured(Flatten(state));
			return null;
		}

		public bool IsEnabled(LogLevel logLevel) => true;

		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
		{
			ArgumentNullException.ThrowIfNull(formatter);
			owner.Add($"{logLevel} {category}: {formatter(state, exception)} {exception}");
			owner.AddStructured(Flatten(state));
		}
	}
}
