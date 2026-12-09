using System.Threading;
using System.Threading.Tasks;

using Autonomics.Models;

namespace Autonomics.Storage;

/// <summary>Answers whether the two databases are reachable, for <c>GET /api/status</c>.</summary>
public interface IDatabaseProbe
{
	/// <summary>Probes the main database.</summary>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The reachability.</returns>
	Task<DependencyStatus> MainAsync(CancellationToken cancellationToken);

	/// <summary>Probes the blob database.</summary>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The reachability.</returns>
	Task<DependencyStatus> BlobsAsync(CancellationToken cancellationToken);
}
