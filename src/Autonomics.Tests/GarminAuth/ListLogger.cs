using Microsoft.Extensions.Logging;

namespace Autonomics.Tests.GarminAuth;

/// <summary>Keeps every formatted message and exception text of the logger it stands in for.</summary>
internal sealed class ListLogger<T> : ILogger<T>
{
	public List<string> Lines { get; } = [];

	public IDisposable? BeginScope<TState>(TState state)
		where TState : notnull => null;

	public bool IsEnabled(LogLevel logLevel) => true;

	public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
	{
		ArgumentNullException.ThrowIfNull(formatter);
		Lines.Add($"{logLevel}: {formatter(state, exception)} {exception}");
	}
}
