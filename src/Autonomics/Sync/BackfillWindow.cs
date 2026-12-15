using System;

using Autonomics.Storage;

namespace Autonomics.Sync;

/// <summary>Plans the next chunk of a history backfill (docs/architecture/GARMIN.md section 4, Backfill).</summary>
internal static class BackfillWindow
{
	/// <summary>The days one backfill run fetches at most.</summary>
	public const int ChunkDays = 30;

	/// <summary>How many years before today a backfill may reach.</summary>
	public const int MaxYears = 5;

	/// <summary>The oldest day a backfill may fetch.</summary>
	/// <param name="today">The local day.</param>
	/// <returns>Today minus <see cref="MaxYears"/> years.</returns>
	public static DateOnly Earliest(DateOnly today) => today.AddYears(-MaxYears);

	/// <summary>
	/// The day the next chunk ends before: after a failed backfill the day after its window (the window again: a stop can leave a day half fetched);
	/// else the oldest stored daily day or the oldest day a finished backfill walked, whichever is older; with neither, the first day of the first sync's window.
	/// </summary>
	/// <param name="today">The local day.</param>
	/// <param name="oldestRawDay">The oldest <c>garmin_daily_raw.date</c>, or <see langword="null"/> when the table is empty.</param>
	/// <param name="progress">Where the backfill of the configured source stands.</param>
	/// <returns>The frontier: the day the next chunk ends before.</returns>
	public static DateOnly Frontier(DateOnly today, DateOnly? oldestRawDay, BackfillProgress progress)
	{
		ArgumentNullException.ThrowIfNull(progress);
		if (progress.FailedWindowTo is { } retry)
		{
			return retry.AddDays(1);
		}

		if (oldestRawDay is { } raw && progress.OldestWalked is { } walked)
		{
			return raw < walked ? raw : walked;
		}

		return oldestRawDay ?? progress.OldestWalked ?? today.AddDays(1 - SyncWindow.MaxDays);
	}

	/// <summary>The next chunk: up to <see cref="ChunkDays"/> days ending the day before <paramref name="frontier"/>, never before <paramref name="from"/>; <see langword="null"/> when nothing is left.</summary>
	/// <param name="from">The oldest day the backfill may fetch.</param>
	/// <param name="frontier">The day the chunk ends before.</param>
	/// <returns>The window, or <see langword="null"/> when the frontier is at or before <paramref name="from"/>.</returns>
	public static SyncWindow? Plan(DateOnly from, DateOnly frontier)
	{
		var to = frontier.AddDays(-1);
		if (to < from)
		{
			return null;
		}

		var start = to.AddDays(1 - ChunkDays);
		return new SyncWindow(start < from ? from : start, to, Full: true);
	}
}
