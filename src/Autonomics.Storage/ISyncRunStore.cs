using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Models;

namespace Autonomics.Storage;

/// <summary>Reads and writes the sync history (<c>sync_runs</c>).</summary>
public interface ISyncRunStore
{
	/// <summary>Returns the most recent runs, newest first.</summary>
	/// <param name="limit">The maximum number of rows (1–200).</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The rows.</returns>
	Task<IReadOnlyList<SyncRunDto>> RecentAsync(int limit, CancellationToken cancellationToken);

	/// <summary>Inserts a <c>running</c> row whose authentication status is <c>Connected</c>.</summary>
	/// <param name="trigger">What started the run.</param>
	/// <param name="windowFrom">The first day of the daily window.</param>
	/// <param name="windowTo">The last day of the daily window.</param>
	/// <param name="authStatus">The authentication status name the run started with.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The stored row.</returns>
	Task<SyncRunDto> StartRunAsync(SyncTrigger trigger, DateOnly windowFrom, DateOnly windowTo, string authStatus, CancellationToken cancellationToken);

	/// <summary>Finishes a run: sets its outcome, counts and finish time.</summary>
	/// <param name="id">The run id.</param>
	/// <param name="finish">What to record.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The stored row.</returns>
	Task<SyncRunDto> FinishRunAsync(long id, SyncRunFinish finish, CancellationToken cancellationToken);

	/// <summary>Records a run that did not contact Garmin.</summary>
	/// <param name="trigger">What started the run.</param>
	/// <param name="authStatus">The authentication status name that forbade the run, or <see langword="null"/> when it was not read.</param>
	/// <param name="reason">Why, or <see langword="null"/>.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The stored row.</returns>
	Task<SyncRunDto> AddSkippedRunAsync(SyncTrigger trigger, string? authStatus, string? reason, CancellationToken cancellationToken);

	/// <summary>Reads the newest run of the configured source (real or mock, never both) that ended <c>succeeded</c> or <c>partial</c>, never a backfill run.</summary>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>Its start and window end, or <see langword="null"/> when none ever did.</returns>
	Task<SyncSuccess?> GetLastSuccessAsync(CancellationToken cancellationToken);

	/// <summary>Marks every <c>running</c> row <c>failed</c> with the error <c>Abandoned</c>: the process that ran it is gone.</summary>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The number of rows marked.</returns>
	Task<int> AbandonRunningAsync(CancellationToken cancellationToken);

	/// <summary>Reads when the newest run of the configured source that stopped on a rate limit or a block finished.</summary>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The finish time, or <see langword="null"/> when no run stopped that way.</returns>
	Task<DateTimeOffset?> GetLastStopAsync(CancellationToken cancellationToken);

	/// <summary>Reads where the backfill of the configured source stands: the oldest day finished backfill runs walked, the window end of a failed newest one, and a partial run's resume range while no later backfill run covers it.</summary>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The progress; its members <see langword="null"/> before the first backfill and while nothing is pending.</returns>
	Task<BackfillProgress> GetBackfillProgressAsync(CancellationToken cancellationToken);
}
