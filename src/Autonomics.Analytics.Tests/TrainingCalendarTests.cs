using Autonomics.Models;

using Shouldly;

using Xunit;

namespace Autonomics.Analytics.Tests;

/// <summary>The training block calendar resolver: block coverage, 1-based week numbering over the block's own wave, and the re-test countdown.</summary>
public sealed class TrainingCalendarTests
{
	private static readonly DateOnly Start = new(2026, 3, 2);

	[Fact]
	public void ResolveShouldReturnNullWithoutACoveringBlock()
	{
		// Act / Assert
		TrainingCalendar.Resolve(null, Start).ShouldBeNull();
		TrainingCalendar.Resolve(new TrainingCalendarSettings(), Start).ShouldBeNull();
		TrainingCalendar.Resolve(Block(Start.AddDays(1), Start.AddDays(28)), Start.AddDays(-1)).ShouldBeNull();
		TrainingCalendar.Resolve(Block(Start.AddDays(1), Start.AddDays(28)), Start.AddDays(29)).ShouldBeNull();
	}

	[Fact]
	public void ResolveShouldNumberWeeksFromTheBlockStartOverTheDefaultWave()
	{
		// Arrange: the default 8-week wave repeats from the block's first day
		var calendar = Block(Start, Start.AddDays(62));

		// Act / Assert
		Week(calendar, Start).ShouldBe(("Base", 1, TrainingWeekType.Build));
		Week(calendar, Start.AddDays(6)).ShouldBe(("Base", 1, TrainingWeekType.Build));
		Week(calendar, Start.AddDays(7)).ShouldBe(("Base", 2, TrainingWeekType.Build));
		Week(calendar, Start.AddDays(21)).ShouldBe(("Base", 4, TrainingWeekType.Deload));
		Week(calendar, Start.AddDays(27)).ShouldBe(("Base", 4, TrainingWeekType.Deload));
		Week(calendar, Start.AddDays(28)).ShouldBe(("Base", 5, TrainingWeekType.Push));
		Week(calendar, Start.AddDays(55)).ShouldBe(("Base", 8, TrainingWeekType.Test));
		Week(calendar, Start.AddDays(56)).ShouldBe(("Base", 9, TrainingWeekType.Build));
	}

	[Fact]
	public void ResolveShouldUseTheBlocksOwnWave()
	{
		// Arrange
		var calendar = Block(Start, Start.AddDays(27), wave: [TrainingWeekType.Deload, TrainingWeekType.Test]);

		// Act / Assert
		Week(calendar, Start).ShouldBe(("Base", 1, TrainingWeekType.Deload));
		Week(calendar, Start.AddDays(7)).ShouldBe(("Base", 2, TrainingWeekType.Test));
		Week(calendar, Start.AddDays(14)).ShouldBe(("Base", 3, TrainingWeekType.Deload));
	}

	[Fact]
	public void ResolveShouldCountTheRetestDateDownToTheDayAndNullItAfter()
	{
		// Arrange
		var retest = Start.AddDays(30);
		var calendar = Block(Start, Start.AddDays(55), retest: retest);

		// Act / Assert
		var before = TrainingCalendar.Resolve(calendar, Start.AddDays(29));
		before.ShouldNotBeNull();
		before.RetestDate.ShouldBe(retest);
		before.DaysUntilRetest.ShouldBe(1);
		var onTheDay = TrainingCalendar.Resolve(calendar, retest);
		onTheDay.ShouldNotBeNull();
		onTheDay.DaysUntilRetest.ShouldBe(0);
		var after = TrainingCalendar.Resolve(calendar, retest.AddDays(1));
		after.ShouldNotBeNull();
		after.DaysUntilRetest.ShouldBeNull();
	}

	[Fact]
	public void ResolveShouldTreatASingleDayBlockAsWeekOne()
	{
		// Arrange / Act
		var day = TrainingCalendar.Resolve(Block(Start, Start), Start);

		// Assert
		day.ShouldNotBeNull();
		(day.BlockName, day.WeekNumber, day.WeekType, day.RetestDate, day.DaysUntilRetest).ShouldBe(("Base", 1, TrainingWeekType.Build, null, null));
	}

	private static TrainingCalendarSettings Block(DateOnly start, DateOnly end, DateOnly? retest = null, IReadOnlyList<TrainingWeekType>? wave = null) =>
		new() { Blocks = [new TrainingBlockSetting { Name = "Base", StartDate = start, EndDate = end, RetestDate = retest, WaveWeeks = wave }] };

	private static (string BlockName, int WeekNumber, TrainingWeekType WeekType) Week(TrainingCalendarSettings calendar, DateOnly date)
	{
		var day = TrainingCalendar.Resolve(calendar, date);
		day.ShouldNotBeNull();
		return (day.BlockName, day.WeekNumber, day.WeekType);
	}
}
