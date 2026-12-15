using System.Globalization;

using Autonomics.ReadModels;

using Microsoft.Extensions.Time.Testing;

using Shouldly;

using Xunit;

namespace Autonomics.Tests.ReadModels;

public sealed class LocalCalendarTests
{
	private static readonly DateTimeOffset Instant = new(2026, 12, 9, 23, 30, 0, TimeSpan.Zero);

	[Theory]
	[InlineData("America/Los_Angeles", 2026, 12, 9, "-08:00")]
	[InlineData("Europe/Berlin", 2026, 12, 10, "+01:00")]
	public void DayOfAndToLocalShouldFollowTheConfiguredZone(string zone, int year, int month, int day, string offset)
	{
		// Arrange
		var calendar = new LocalCalendar(zone);

		// Act / Assert
		calendar.ZoneId.ShouldBe(zone);
		calendar.DayOf(Instant).ShouldBe(new DateOnly(year, month, day));
		calendar.Today(new FakeTimeProvider(Instant)).ShouldBe(new DateOnly(year, month, day));
		calendar.ToLocal(Instant).ToString("zzz", CultureInfo.InvariantCulture).ShouldBe(offset);
	}

	[Theory]
	[InlineData(null, "2026-12-15")]
	[InlineData("2026-12-14", "2026-12-15")]
	[InlineData("2026-12-15", "2026-12-15")]
	[InlineData("2026-12-16", "2026-12-16")]
	[InlineData("2026-12-17", "2026-12-15")]
	public void CurrentDayShouldBeTomorrowOnlyWhenTheNewestRawDayIsTomorrow(string? newest, string expected)
	{
		// Arrange: 2026-12-16T06:30Z is 2026-12-15 22:30 in Los Angeles
		var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 16, 6, 30, 0, TimeSpan.Zero));
		var today = new LocalCalendar("America/Los_Angeles").Today(clock);
		today.ShouldBe(new DateOnly(2026, 12, 15));
		DateOnly? raw = newest is null ? null : DateOnly.Parse(newest, CultureInfo.InvariantCulture);

		// Act / Assert
		LocalCalendar.CurrentDay(today, raw).ShouldBe(DateOnly.Parse(expected, CultureInfo.InvariantCulture));
	}

	[Fact]
	public void ConstructorShouldRejectAnUnknownZone()
	{
		// Arrange / Act / Assert
		Should.Throw<TimeZoneNotFoundException>(() => new LocalCalendar("Mars/Olympus"));
	}
}
