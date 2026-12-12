using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Autonomics.ReadModels;

/// <summary>The app's copy of the garmin-sync CronJob times, locked to both manifests and to <c>Calendar:TimeZone</c> by <c>SyncScheduleTests</c> (docs/architecture/GARMIN.md §4).</summary>
public static class SyncSchedule
{
	private const int HorizonDays = 8;

	/// <summary>Gets the CronJobs, in the order of the manifests.</summary>
	public static IReadOnlyList<ScheduledSyncJob> Jobs { get; } =
	[
		new("garmin-sync-morning", 30, [5, 6, 7]),
		new("garmin-sync-day", 0, [9, 12, 15, 17, 19, 21, 23]),
	];

	/// <summary>Returns the next tick of <see cref="Jobs"/> strictly after an instant.</summary>
	/// <param name="instant">The instant; a tick at exactly this instant has already fired.</param>
	/// <param name="zone">The zone the ticks are wall-clock times in.</param>
	/// <returns>The tick, in UTC.</returns>
	public static DateTimeOffset NextAfter(DateTimeOffset instant, TimeZoneInfo zone) => NextAfter(Jobs, instant, zone);

	/// <summary>Returns the next tick of some jobs strictly after an instant. A local time that does not exist is skipped; one that exists twice takes the earlier instant.</summary>
	/// <param name="jobs">The jobs.</param>
	/// <param name="instant">The instant; a tick at exactly this instant has already fired.</param>
	/// <param name="zone">The zone the ticks are wall-clock times in.</param>
	/// <returns>The tick, in UTC.</returns>
	/// <exception cref="InvalidOperationException">No tick falls within eight days.</exception>
	public static DateTimeOffset NextAfter(IReadOnlyList<ScheduledSyncJob> jobs, DateTimeOffset instant, TimeZoneInfo zone)
	{
		ArgumentNullException.ThrowIfNull(jobs);
		ArgumentNullException.ThrowIfNull(zone);
		var firstDay = TimeZoneInfo.ConvertTime(instant, zone).Date;
		for (var offset = 0; offset < HorizonDays; offset++)
		{
			var day = firstDay.AddDays(offset);
			var ticks = jobs
				.SelectMany(job => job.Hours.Select(hour => day.AddHours(hour).AddMinutes(job.Minute)))
				.Where(local => !zone.IsInvalidTime(local))
				.Select(local => ToUtc(local, zone))
				.Where(tick => tick > instant)
				.ToList();
			if (ticks.Count > 0)
			{
				return ticks.Min();
			}
		}

		throw new InvalidOperationException("The sync schedule has no tick within " + HorizonDays.ToString(CultureInfo.InvariantCulture) + " days.");
	}

	private static DateTimeOffset ToUtc(DateTime local, TimeZoneInfo zone)
	{
		var utcOffset = zone.IsAmbiguousTime(local) ? zone.GetAmbiguousTimeOffsets(local).Max() : zone.GetUtcOffset(local);
		return new DateTimeOffset(local, utcOffset).ToUniversalTime();
	}
}
