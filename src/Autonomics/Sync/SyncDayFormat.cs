using System;
using System.Globalization;

namespace Autonomics.Sync;

/// <summary>The one day format a sync row stores: <c>yyyy-MM-dd</c>, invariant culture (docs/architecture/DATA-MODEL.md §5, GARMIN.md §4).</summary>
internal static class SyncDayFormat
{
	/// <summary>Formats a day the way <c>sync_runs.failed_steps</c> and the run log store it.</summary>
	/// <param name="day">The day.</param>
	/// <returns>The <c>yyyy-MM-dd</c> text.</returns>
	public static string Format(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
