using System;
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

	/// <summary>Starts a backfill run: up to <see cref="BackfillWindow.ChunkDays"/> days below the oldest fetched day, never before <paramref name="from"/> (docs/architecture/GARMIN.md §4).</summary>
	/// <param name="from">The oldest day the backfill may fetch, at most <see cref="BackfillWindow.MaxYears"/> years before today.</param>
	/// <param name="cancellationToken">The caller's token; it ends only this call, never the run.</param>
	/// <returns>As <see cref="StartAsync"/>, or <see cref="SyncBackfillRefused"/> when nothing may or need be fetched (no row recorded).</returns>
	Task<SyncStart> StartBackfillAsync(DateOnly from, CancellationToken cancellationToken);
}
