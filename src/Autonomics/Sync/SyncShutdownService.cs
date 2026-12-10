using System.Threading;
using System.Threading.Tasks;

using Microsoft.Extensions.Hosting;

namespace Autonomics.Sync;

/// <summary>
/// Holds the host open at shutdown until the running sync has recorded its end. The run is a task the service owns, not a hosted service, so
/// without this the host would dispose its service provider while the run still re-projects and writes its row after the stopping token fired.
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
		if (_sync.CurrentRun is { } run)
		{
			// Never throws: a faulted run was logged by the run, and the host's shutdown timeout cancels the delay.
			await Task.WhenAny(run, Task.Delay(Timeout.Infinite, cancellationToken)).ConfigureAwait(false);
		}
	}
}
