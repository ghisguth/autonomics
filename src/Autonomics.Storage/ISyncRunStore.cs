using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Models;

namespace Autonomics.Storage;

/// <summary>Reads and writes the sync history (<c>sync_runs</c>).</summary>
public interface ISyncRunStore
{
	/// <summary>Records a run that the bootstrap stub endpoint accepted.</summary>
	/// <param name="trigger">What started the run.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The stored row.</returns>
	Task<SyncRunDto> AddStubRunAsync(SyncTrigger trigger, CancellationToken cancellationToken);

	/// <summary>Returns the most recent runs, newest first.</summary>
	/// <param name="limit">The maximum number of rows (1–200).</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The rows.</returns>
	Task<IReadOnlyList<SyncRunDto>> RecentAsync(int limit, CancellationToken cancellationToken);
}
