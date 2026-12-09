using System.Threading;
using System.Threading.Tasks;

using Autonomics.Console;

namespace Autonomics.Seeder.Commands;

/// <summary>
/// <c>sync</c> and <c>blobs-sync</c>. Not implemented until task M0.7; it says so and fails rather than pretending to
/// succeed.
/// </summary>
public sealed class SyncCommand : ISeederCommand
{
	private readonly IRichConsole _console;

	/// <summary>Initializes a new instance of the <see cref="SyncCommand"/> class.</summary>
	/// <param name="name">The command name (<c>sync</c> or <c>blobs-sync</c>).</param>
	/// <param name="console">The console.</param>
	public SyncCommand(string name, IRichConsole console)
	{
		Name = name;
		_console = console;
	}

	/// <inheritdoc />
	public string Name { get; }

	/// <inheritdoc />
	public Task<int> ExecuteAsync(CancellationToken cancellationToken)
	{
		_console.WriteBadge(StatusBadge.Error, $"'{Name}' is not implemented yet (task M0.7).");
		return Task.FromResult(1);
	}
}
