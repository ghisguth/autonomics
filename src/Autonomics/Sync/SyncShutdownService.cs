using System.Threading;
using System.Threading.Tasks;

using Microsoft.Extensions.Hosting;

namespace Autonomics.Sync;

/// <summary>
/// Holds the host open at shutdown until every run the process started has recorded its end — the newest run and, when the process ran one,
/// the backfill job's task, whose chunk can start after a sync ran during a pause. The runs are tasks the service owns, not hosted services, so
/// without this the host would dispose its service provider while a run still re-projects and writes its row after the stopping token fired.
/// </summary>
internal sealed class SyncShutdownService : IHostedService
{
	private readonly SyncService _sync;

	public SyncShutdownService(SyncService sync)
	{
		_sync = sync;
	}

	public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

	public async Task StopAsync(CancellationToken cancellationToken)
	{
		var current = _sync.CurrentRun;
		var job = _sync.BackfillJob;
		if (current is null && job is null)
		{
			return;
		}

		// Never throws: a faulted run was logged by the run, and the host's shutdown timeout cancels the delay.
		await Task.WhenAny(
			current is not null && job is not null ? Task.WhenAll(current, job) : current ?? job!,
			Task.Delay(Timeout.Infinite, cancellationToken)).ConfigureAwait(false);
	}
}
