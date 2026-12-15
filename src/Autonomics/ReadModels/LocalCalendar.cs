using System;

namespace Autonomics.ReadModels;

/// <summary>The calendar the single user lives by: "today" is a day in the configured zone (<c>Calendar:TimeZone</c>), never the server's or UTC's (docs/PROJECT.md).</summary>
public sealed class LocalCalendar
{
	/// <summary>Initializes a new instance of the <see cref="LocalCalendar"/> class.</summary>
	/// <param name="zoneId">The IANA id of the time zone; it must be known to the host (<see cref="TimeZoneInfo.FindSystemTimeZoneById"/>).</param>
	public LocalCalendar(string zoneId)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(zoneId);
		Zone = TimeZoneInfo.FindSystemTimeZoneById(zoneId);
		ZoneId = zoneId;
	}

	/// <summary>Gets the IANA id of the calendar's time zone.</summary>
	public string ZoneId { get; }

	/// <summary>Gets the calendar's time zone.</summary>
	public TimeZoneInfo Zone { get; }

	/// <summary>Returns the current day: <paramref name="today"/>, or the day after when <paramref name="newestRawDay"/> is exactly that day — the watch's day after an eastward trip; a row dated further ahead never moves the day.</summary>
	/// <param name="today">The day in the configured zone.</param>
	/// <param name="newestRawDay">The newest <c>garmin_daily_raw</c> day, or <see langword="null"/> when the table is empty.</param>
	/// <returns><paramref name="today"/> plus one day when <paramref name="newestRawDay"/> equals it, else <paramref name="today"/>.</returns>
	public static DateOnly CurrentDay(DateOnly today, DateOnly? newestRawDay) => newestRawDay == today.AddDays(1) ? today.AddDays(1) : today;

	/// <summary>Returns the current local day.</summary>
	/// <param name="time">The clock.</param>
	/// <returns>The day in <see cref="ZoneId"/>.</returns>
	public DateOnly Today(TimeProvider time)
	{
		ArgumentNullException.ThrowIfNull(time);
		return DayOf(time.GetUtcNow());
	}

	/// <summary>Returns the local day of an instant.</summary>
	/// <param name="instant">The instant.</param>
	/// <returns>The day in <see cref="ZoneId"/>.</returns>
	public DateOnly DayOf(DateTimeOffset instant) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, Zone).DateTime);

	/// <summary>Returns an instant as local wall-clock time with the zone's offset at that instant.</summary>
	/// <param name="instant">The instant.</param>
	/// <returns>The same instant with the offset of <see cref="ZoneId"/> (for example <c>-08:00</c>).</returns>
	public DateTimeOffset ToLocal(DateTimeOffset instant) => TimeZoneInfo.ConvertTime(instant, Zone);
}
