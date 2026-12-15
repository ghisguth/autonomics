using Autonomics.ReadModels;
using Autonomics.Storage;
using Autonomics.Sync;

using Shouldly;

using Xunit;

namespace Autonomics.Tests.Sync;

public sealed class SyncWindowTests
{
	private static readonly LocalCalendar LosAngeles = new("America/Los_Angeles");
	private static readonly DateOnly Today = new(2026, 12, 9);

	[Fact]
	public void PlanShouldCoverSixtyDaysWithNoHistoryAndAnEmptyTable()
	{
		// Arrange / Act
		var window = SyncWindow.Plan(Today, LosAngeles, null, null);

		// Assert
		window.ShouldBe(new SyncWindow(Today.AddDays(-59), Today, Full: true, Probe: Today.AddDays(1)));
	}

	[Fact]
	public void PlanShouldRefetchTheArchiveSLastDayWithNoSuccessfulRun()
	{
		// Arrange / Act
		var window = SyncWindow.Plan(Today, LosAngeles, null, new DateOnly(2026, 12, 6));

		// Assert
		window.ShouldBe(new SyncWindow(new DateOnly(2026, 12, 3), Today, Full: true, Probe: Today.AddDays(1)));
	}

	[Fact]
	public void PlanShouldCoverAWeekAfterAYesterdaySuccess()
	{
		// Arrange
		var success = SuccessOn(Today.AddDays(-1), Today.AddDays(-1));

		// Act
		var window = SyncWindow.Plan(Today, LosAngeles, success, new DateOnly(2026, 12, 8));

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
		var window = SyncWindow.Plan(Today, LosAngeles, success, null);

		// Assert
		window.ShouldBe(new SyncWindow(Today.AddDays(-10), Today, Full: true, Probe: Today.AddDays(1)));
		(window.To.DayNumber - window.From.DayNumber + 1).ShouldBe(11);
	}

	[Fact]
	public void PlanShouldCapAnOutageAtSixtyDays()
	{
		// Arrange
		var success = SuccessOn(Today.AddDays(-100), Today.AddDays(-100));

		// Act
		var window = SyncWindow.Plan(Today, LosAngeles, success, null);

		// Assert
		window.ShouldBe(new SyncWindow(Today.AddDays(-59), Today, Full: true, Probe: Today.AddDays(1)));
	}

	[Fact]
	public void PlanShouldBeShortAfterASuccessToday()
	{
		// Arrange
		var success = SuccessOn(Today, Today);

		// Act
		var window = SyncWindow.Plan(Today, LosAngeles, success, Today);

		// Assert
		window.ShouldBe(new SyncWindow(Today.AddDays(-1), Today, Full: false, Probe: Today.AddDays(1)));
	}

	[Fact]
	public void PlanShouldNotBeShortForASuccessAt2330LocalThatIsTheNextUtcDay()
	{
		// Arrange: 23:30 PST on 2026-12-08 is 07:30Z on 2026-12-09.
		var success = new SyncSuccess(new DateTimeOffset(2026, 12, 9, 7, 30, 0, TimeSpan.Zero), new DateOnly(2026, 12, 8));

		// Act
		var window = SyncWindow.Plan(Today, LosAngeles, success, null);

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
		var window = SyncWindow.Plan(Today, LosAngeles, success, null);

		// Assert
		window.ShouldBe(new SyncWindow(Today.AddDays(-20), Today, Full: true, Probe: Today.AddDays(1)));
	}

	[Fact]
	public void PlanShouldKeepAWeekWhenTheMissedDayIsInsideIt()
	{
		// Arrange
		var success = SuccessOn(Today.AddDays(-1), Today.AddDays(-1)) with { ResumeFrom = Today.AddDays(-2) };

		// Act
		var window = SyncWindow.Plan(Today, LosAngeles, success, null);

		// Assert
		window.ShouldBe(new SyncWindow(Today.AddDays(-6), Today, Full: true, Probe: Today.AddDays(1)));
	}

	[Fact]
	public void PlanShouldClampTheMissedDayToSixtyDays()
	{
		// Arrange
		var success = SuccessOn(Today.AddDays(-1), Today.AddDays(-1)) with { ResumeFrom = Today.AddDays(-100) };

		// Act
		var window = SyncWindow.Plan(Today, LosAngeles, success, null);

		// Assert
		window.ShouldBe(new SyncWindow(Today.AddDays(-59), Today, Full: true, Probe: Today.AddDays(1)));
	}

	[Fact]
	public void PlanShouldBeFullForARunThatStartedTodayWhenADayWasMissed()
	{
		// Arrange
		var success = SuccessOn(Today, Today) with { ResumeFrom = Today.AddDays(-3) };

		// Act
		var window = SyncWindow.Plan(Today, LosAngeles, success, null);

		// Assert
		window.ShouldBe(new SyncWindow(Today.AddDays(-6), Today, Full: true, Probe: Today.AddDays(1)));
	}

	[Fact]
	public void PlanShouldBeShortForARunThatStartedTodayWithNoMissedDay()
	{
		// Arrange
		var success = SuccessOn(Today, Today) with { ResumeFrom = null };

		// Act
		var window = SyncWindow.Plan(Today, LosAngeles, success, null);

		// Assert
		window.ShouldBe(new SyncWindow(Today.AddDays(-1), Today, Full: false, Probe: Today.AddDays(1)));
	}

	[Fact]
	public void PlanShouldEndOnTheWatchDayWhenTheRawTableHoldsIt()
	{
		// Arrange / Act
		var window = SyncWindow.Plan(Today, LosAngeles, null, Today.AddDays(1));

		// Assert
		window.ShouldBe(new SyncWindow(Today.AddDays(-5), Today.AddDays(1), Full: true));
	}

	[Fact]
	public void PlanShouldProbeTheDayAfterWhenTheWindowEndsToday()
	{
		// Arrange / Act
		var window = SyncWindow.Plan(Today, LosAngeles, null, Today);

		// Assert
		window.To.ShouldBe(Today);
		window.Probe.ShouldBe(Today.AddDays(1));
	}

	[Fact]
	public void PlanShouldBeShortFromTheWatchDay()
	{
		// Arrange
		var success = SuccessOn(Today, Today);

		// Act
		var window = SyncWindow.Plan(Today, LosAngeles, success, Today.AddDays(1));

		// Assert
		window.ShouldBe(new SyncWindow(Today, Today.AddDays(1), Full: false));
	}

	[Fact]
	public void DayOfShouldReadTheLocalCalendarDay()
	{
		// Arrange / Act / Assert
		LosAngeles.DayOf(new DateTimeOffset(2026, 12, 9, 7, 30, 0, TimeSpan.Zero)).ShouldBe(new DateOnly(2026, 12, 8));
		LosAngeles.DayOf(new DateTimeOffset(2026, 12, 9, 8, 0, 0, TimeSpan.Zero)).ShouldBe(new DateOnly(2026, 12, 9));
	}

	[Fact]
	public void PlanShouldCountARunAsTodaysOnlyInTheZoneWhereItStartedToday()
	{
		// Arrange: 2026-12-09T23:30Z is the 9th in Los Angeles and the 10th in Berlin; today is the 10th.
		var today = new DateOnly(2026, 12, 10);
		var success = new SyncSuccess(new DateTimeOffset(2026, 12, 9, 23, 30, 0, TimeSpan.Zero), new DateOnly(2026, 12, 9)) with { ResumeFrom = null };

		// Act
		var berlin = SyncWindow.Plan(today, new LocalCalendar("Europe/Berlin"), success, null);
		var losAngeles = SyncWindow.Plan(today, LosAngeles, success, null);

		// Assert
		berlin.ShouldBe(new SyncWindow(today.AddDays(-1), today, Full: false, Probe: today.AddDays(1)));
		losAngeles.Full.ShouldBeTrue();
	}

	private static SyncSuccess SuccessOn(DateOnly startedLocalDay, DateOnly windowTo) =>
		new(new DateTimeOffset(startedLocalDay.ToDateTime(new TimeOnly(12, 0)), TimeSpan.FromHours(-8)), windowTo);
}
