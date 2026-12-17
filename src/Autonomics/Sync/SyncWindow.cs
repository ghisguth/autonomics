using System;

using Autonomics.ReadModels;
using Autonomics.Storage;

namespace Autonomics.Sync;

/// <summary>The days a run re-fetches (docs/architecture/GARMIN.md §4).</summary>
/// <param name="From">The first day.</param>
/// <param name="To">The last day: the current day (<see cref="LocalCalendar.CurrentDay"/> — today, or the watch's day when the raw table already holds a row dated it), or for a backfill run the day before the oldest fetched day.</param>
/// <param name="Full">Whether the window is the full one (the short window is the two days ending on <paramref name="To"/>).</param>
/// <param name="Probe">The day to probe for a finished sleep while the window ends on today, else <see langword="null"/>; a backfill never probes.</param>
public readonly record struct SyncWindow(DateOnly From, DateOnly To, bool Full, DateOnly? Probe = null)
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
	/// The two days ending on the current day when a run already succeeded today (local calendar) and covered every day of its window; else from the day the last run left to fetch again
	/// (<see cref="SyncSuccess.ResumeFrom"/>), or from its window's end when it covered them all, at least a week back and at most 60 days, counting back from the current day
	/// (<see cref="LocalCalendar.CurrentDay"/>). <c>Probe</c> is the day after today when the window ends on today, else <see langword="null"/>.
	/// </returns>
	public static SyncWindow Plan(DateOnly today, LocalCalendar calendar, SyncSuccess? lastSuccess, DateOnly? newestRawDay)
	{
		ArgumentNullException.ThrowIfNull(calendar);
		var to = LocalCalendar.CurrentDay(today, newestRawDay);
		DateOnly? probe = to == today ? today.AddDays(1) : null;
		var resume = lastSuccess?.ResumeFrom;
		if (resume is null && lastSuccess is not null && calendar.DayOf(lastSuccess.StartedAt) == today)
		{
			return new SyncWindow(to.AddDays(-1), to, Full: false, probe);
		}

		var cursor = resume ?? lastSuccess?.WindowTo ?? newestRawDay ?? to.AddDays(1 - MaxDays);
		var latestStart = LeftOut(to);
		var earliestStart = to.AddDays(1 - MaxDays);
		var from = cursor < latestStart ? cursor : latestStart;
		return new SyncWindow(from < earliestStart ? earliestStart : from, to, Full: true, probe);
	}

	/// <summary>The newest day a window's seven-day minimum (<see cref="MinDays"/>) leaves out: a retry day at or before it is held for one retry.</summary>
	/// <param name="windowTo">The window's last day.</param>
	/// <returns>The day <c>windowTo</c> minus <c>MinDays - 1</c>.</returns>
	internal static DateOnly LeftOut(DateOnly windowTo) => windowTo.AddDays(1 - MinDays);
}
