using System;

namespace Autonomics.Storage;

/// <summary>Where the history backfill of the configured source stands (docs/architecture/GARMIN.md section 4, Backfill).</summary>
/// <param name="OldestWalked">The oldest <c>window_from</c> of a backfill run that ended <c>succeeded</c> or <c>partial</c>: every day from there up was walked; <see langword="null"/> when none did.</param>
/// <param name="FailedWindowTo">The <c>window_to</c> of the newest finished backfill run when it ended <c>failed</c> (its window is planned again), else <see langword="null"/>.</param>
/// <param name="PendingRetry">The newest partial backfill row's <c>resume_from</c> with its <c>window_to</c>, when no later same-source backfill run's window covers that range — the durable retry the next backfill fetches first; <see langword="null"/> when none is pending.</param>
public sealed record BackfillProgress(DateOnly? OldestWalked, DateOnly? FailedWindowTo, BackfillPendingRetry? PendingRetry = null);
