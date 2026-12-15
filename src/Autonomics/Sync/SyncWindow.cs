using System;

using Autonomics.ReadModels;
using Autonomics.Storage;

namespace Autonomics.Sync;

/// <summary>The days a run re-fetches (docs/architecture/GARMIN.md §4).</summary>
/// <param name="From">The first day.</param>
/// <param name="To">The last day: today, or for a backfill run the day before the oldest fetched day.</param>
/// <param name="Full">Whether the window is the full one (the short window is yesterday and today).</param>
public readonly record struct SyncWindow(DateOnly From, DateOnly To, bool Full)
{
	/// <summary>The days a full window reaches back at most, the POC default of 60 days including today.</summary>
	public const int MaxDays = 60;

	/// <summary>The days a full window always covers: today and the six before.</summary>
	public const int MinDays = 7;

	/// <summary>Plans the window of one run.</summary>
	/// <param name="today">The local day.</param>
	/// <param name="calendar">The calendar that says which local day the last run started on.</param>
	/// <param name="lastSuccess">The newest run that ended <c>succeeded</c> or <c>partial</c>, or <see langword="null"/>.</param>
	/// <param name="newestRawDay">The newest <c>garmin_daily_raw.date</c>, or <see langword="null"/> when the table is empty.</param>
	/// <returns>
	/// Yesterday and today when a run already succeeded today (local calendar) and covered every day of its window; else from the day the last run left to fetch again
	/// (<see cref="SyncSuccess.ResumeFrom"/>), or from its window's end when it covered them all, at least a week back and at most 60 days, to today.
	/// </returns>
	public static SyncWindow Plan(DateOnly today, LocalCalendar calendar, SyncSuccess? lastSuccess, DateOnly? newestRawDay)
	{
		ArgumentNullException.ThrowIfNull(calendar);
		var resume = lastSuccess?.ResumeFrom;
		if (resume is null && lastSuccess is not null && calendar.DayOf(lastSuccess.StartedAt) == today)
		{
			return new SyncWindow(today.AddDays(-1), today, Full: false);
		}

		var cursor = resume ?? lastSuccess?.WindowTo ?? newestRawDay ?? today.AddDays(1 - MaxDays);
		var latestStart = today.AddDays(1 - MinDays);
		var earliestStart = today.AddDays(1 - MaxDays);
		var from = cursor < latestStart ? cursor : latestStart;
		return new SyncWindow(from < earliestStart ? earliestStart : from, today, Full: true);
	}
}
