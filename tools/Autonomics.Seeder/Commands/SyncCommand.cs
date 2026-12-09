using System.Threading;
using System.Threading.Tasks;

using Autonomics.Console;

namespace Autonomics.Seeder.Commands;

/// <summary>
/// A command whose task has not landed (<c>sync</c> and <c>blobs-sync</c>: M0.7; <c>blobs-seed</c>: M0.6). It says so
/// and fails rather than pretending to succeed.
/// </summary>
public sealed class SyncCommand : ISeederCommand
{
	private readonly IRichConsole _console;
	private readonly string _task;

	/// <summary>Initializes a new instance of the <see cref="SyncCommand"/> class.</summary>
	/// <param name="name">The command name.</param>
	/// <param name="task">The registry task that implements it (<c>M0.7</c>).</param>
	/// <param name="console">The console.</param>
	public SyncCommand(string name, string task, IRichConsole console)
	{
		Name = name;
		_task = task;
		_console = console;
	}

	/// <inheritdoc />
	public string Name { get; }

	/// <inheritdoc />
	public Task<int> ExecuteAsync(CancellationToken cancellationToken)
	{
		_console.WriteBadge(StatusBadge.Error, $"'{Name}' is not implemented yet (task {_task}).");
		return Task.FromResult(1);
	}
}
