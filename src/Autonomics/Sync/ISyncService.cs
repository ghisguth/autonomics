using System.Threading;
using System.Threading.Tasks;

using Autonomics.Models;

namespace Autonomics.Sync;

/// <summary>Runs one Garmin sync (docs/architecture/GARMIN.md §4). It is a singleton: one run at a time per process.</summary>
public interface ISyncService
{
	/// <summary>Starts a run, unless one is running, cooling down or the Garmin session is not connected.</summary>
	/// <param name="trigger">What starts the run.</param>
	/// <param name="cancellationToken">The caller's token; it ends only this call, never the run, which belongs to the application's lifetime.</param>
	/// <returns><see cref="SyncStarted"/> with the running row and a task for the finished one, <see cref="SyncAlreadyRunning"/> with the running row, or <see cref="SyncSkipped"/> with the row recorded.</returns>
	Task<SyncStart> StartAsync(SyncTrigger trigger, CancellationToken cancellationToken);
}
