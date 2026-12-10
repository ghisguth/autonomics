using System;

namespace Autonomics.ReadModels;

/// <summary>The calendar the single user lives by: "today" is a Los Angeles day, never the server's or UTC's (docs/PROJECT.md).</summary>
internal static class LocalCalendar
{
	/// <summary>The IANA id of the user's time zone.</summary>
	public const string ZoneId = "America/Los_Angeles";

	private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById(ZoneId);

	/// <summary>Returns the current local day.</summary>
	/// <param name="time">The clock.</param>
	/// <returns>The day in <see cref="ZoneId"/>.</returns>
	public static DateOnly Today(TimeProvider time)
	{
		ArgumentNullException.ThrowIfNull(time);
		return DayOf(time.GetUtcNow());
	}

	/// <summary>Returns the local day of an instant.</summary>
	/// <param name="instant">The instant.</param>
	/// <returns>The day in <see cref="ZoneId"/>.</returns>
	public static DateOnly DayOf(DateTimeOffset instant) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, Zone).DateTime);

	/// <summary>Returns an instant as local wall-clock time with the zone's offset at that instant.</summary>
	/// <param name="instant">The instant.</param>
	/// <returns>The same instant with the offset of <see cref="ZoneId"/> (for example <c>-08:00</c>).</returns>
	public static DateTimeOffset ToLocal(DateTimeOffset instant) => TimeZoneInfo.ConvertTime(instant, Zone);
}
