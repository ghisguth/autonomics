using Autonomics.ReadModels;
using Autonomics.Storage;
using Autonomics.Sync;

using Shouldly;

using Xunit;

namespace Autonomics.Tests.Sync;

public sealed class SyncWindowTests
{
	private static readonly DateOnly Today = new(2026, 12, 9);

	[Fact]
	public void PlanShouldCoverSixtyDaysWithNoHistoryAndAnEmptyTable()
	{
		// Arrange / Act
		var window = SyncWindow.Plan(Today, null, null);

		// Assert
		window.ShouldBe(new SyncWindow(Today.AddDays(-59), Today, Full: true));
	}

	[Fact]
	public void PlanShouldRefetchTheArchiveSLastDayWithNoSuccessfulRun()
	{
		// Arrange / Act
		var window = SyncWindow.Plan(Today, null, new DateOnly(2026, 12, 6));

		// Assert
		window.ShouldBe(new SyncWindow(new DateOnly(2026, 12, 3), Today, Full: true));
	}

	[Fact]
	public void PlanShouldCoverAWeekAfterAYesterdaySuccess()
	{
		// Arrange
		var success = SuccessOn(Today.AddDays(-1), Today.AddDays(-1));

		// Act
		var window = SyncWindow.Plan(Today, success, new DateOnly(2026, 12, 8));

		// Assert
		window.From.ShouldBe(Today.AddDays(-6));
		window.To.ShouldBe(Today);
		window.Full.ShouldBeTrue();
		(window.To.DayNumber - window.From.DayNumber + 1).ShouldBe(7);
	}

	[Fact]
	public void PlanShouldFillAnOutageSinceTheLastSuccessWindow()
	{
		// Arrange
		var success = SuccessOn(Today.AddDays(-10), Today.AddDays(-10));

		// Act
		var window = SyncWindow.Plan(Today, success, null);

		// Assert
		window.ShouldBe(new SyncWindow(Today.AddDays(-10), Today, Full: true));
		(window.To.DayNumber - window.From.DayNumber + 1).ShouldBe(11);
	}

	[Fact]
	public void PlanShouldCapAnOutageAtSixtyDays()
	{
		// Arrange
		var success = SuccessOn(Today.AddDays(-100), Today.AddDays(-100));

		// Act
		var window = SyncWindow.Plan(Today, success, null);

		// Assert
		window.ShouldBe(new SyncWindow(Today.AddDays(-59), Today, Full: true));
	}

	[Fact]
	public void PlanShouldBeShortAfterASuccessToday()
	{
		// Arrange
		var success = SuccessOn(Today, Today);

		// Act
		var window = SyncWindow.Plan(Today, success, Today);

		// Assert
		window.ShouldBe(new SyncWindow(Today.AddDays(-1), Today, Full: false));
	}

	[Fact]
	public void PlanShouldNotBeShortForASuccessAt2330LocalThatIsTheNextUtcDay()
	{
		// Arrange: 23:30 PST on 2026-12-08 is 07:30Z on 2026-12-09.
		var success = new SyncSuccess(new DateTimeOffset(2026, 12, 9, 7, 30, 0, TimeSpan.Zero), new DateOnly(2026, 12, 8));

		// Act
		var window = SyncWindow.Plan(Today, success, null);

		// Assert
		window.Full.ShouldBeTrue();
		window.From.ShouldBe(Today.AddDays(-6));
	}

	[Fact]
	public void PlanShouldResumeAtTheOldestMissedDayOlderThanAWeek()
	{
		// Arrange
		var success = SuccessOn(Today.AddDays(-1), Today.AddDays(-1)) with { ResumeFrom = Today.AddDays(-20) };

		// Act
		var window = SyncWindow.Plan(Today, success, null);

		// Assert
		window.ShouldBe(new SyncWindow(Today.AddDays(-20), Today, Full: true));
	}

	[Fact]
	public void PlanShouldKeepAWeekWhenTheMissedDayIsInsideIt()
	{
		// Arrange
		var success = SuccessOn(Today.AddDays(-1), Today.AddDays(-1)) with { ResumeFrom = Today.AddDays(-2) };

		// Act
		var window = SyncWindow.Plan(Today, success, null);

		// Assert
		window.ShouldBe(new SyncWindow(Today.AddDays(-6), Today, Full: true));
	}

	[Fact]
	public void PlanShouldClampTheMissedDayToSixtyDays()
	{
		// Arrange
		var success = SuccessOn(Today.AddDays(-1), Today.AddDays(-1)) with { ResumeFrom = Today.AddDays(-100) };

		// Act
		var window = SyncWindow.Plan(Today, success, null);

		// Assert
		window.ShouldBe(new SyncWindow(Today.AddDays(-59), Today, Full: true));
	}

	[Fact]
	public void PlanShouldBeFullForARunThatStartedTodayWhenADayWasMissed()
	{
		// Arrange
		var success = SuccessOn(Today, Today) with { ResumeFrom = Today.AddDays(-3) };

		// Act
		var window = SyncWindow.Plan(Today, success, null);

		// Assert
		window.ShouldBe(new SyncWindow(Today.AddDays(-6), Today, Full: true));
	}

	[Fact]
	public void PlanShouldBeShortForARunThatStartedTodayWithNoMissedDay()
	{
		// Arrange
		var success = SuccessOn(Today, Today) with { ResumeFrom = null };

		// Act
		var window = SyncWindow.Plan(Today, success, null);

		// Assert
		window.ShouldBe(new SyncWindow(Today.AddDays(-1), Today, Full: false));
	}

	[Fact]
	public void DayOfShouldReadTheLocalCalendarDay()
	{
		// Arrange / Act / Assert
		LocalCalendar.DayOf(new DateTimeOffset(2026, 12, 9, 7, 30, 0, TimeSpan.Zero)).ShouldBe(new DateOnly(2026, 12, 8));
		LocalCalendar.DayOf(new DateTimeOffset(2026, 12, 9, 8, 0, 0, TimeSpan.Zero)).ShouldBe(new DateOnly(2026, 12, 9));
	}

	private static SyncSuccess SuccessOn(DateOnly startedLocalDay, DateOnly windowTo) =>
		new(new DateTimeOffset(startedLocalDay.ToDateTime(new TimeOnly(12, 0)), TimeSpan.FromHours(-8)), windowTo);
}
