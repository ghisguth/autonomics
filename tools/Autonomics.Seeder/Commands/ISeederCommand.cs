using System.Threading;
using System.Threading.Tasks;

namespace Autonomics.Seeder.Commands;

/// <summary>One seeder command, selected by name.</summary>
public interface ISeederCommand
{
	/// <summary>Gets the command name on the command line.</summary>
	string Name { get; }

	/// <summary>Runs the command.</summary>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The process exit code.</returns>
	Task<int> ExecuteAsync(CancellationToken cancellationToken);
}
