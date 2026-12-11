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
		calendar.ToLocal(Instant).ToString("zzz", System.Globalization.CultureInfo.InvariantCulture).ShouldBe(offset);
	}

	[Fact]
	public void ConstructorShouldRejectAnUnknownZone()
	{
		// Arrange / Act / Assert
		Should.Throw<TimeZoneNotFoundException>(() => new LocalCalendar("Mars/Olympus"));
	}
}
