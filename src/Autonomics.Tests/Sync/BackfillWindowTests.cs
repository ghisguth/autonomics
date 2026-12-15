using Autonomics.Storage;
using Autonomics.Sync;

using Shouldly;

using Xunit;

namespace Autonomics.Tests.Sync;

public sealed class BackfillWindowTests
{
	private static readonly DateOnly Today = new(2026, 12, 9);

	[Fact]
	public void PlanShouldEndTheDayBeforeTheFrontierAndSpanThirtyDays()
	{
		// Arrange / Act
		var window = BackfillWindow.Plan(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 6));

		// Assert
		window.ShouldBe(new SyncWindow(new DateOnly(2026, 11, 6), new DateOnly(2026, 12, 5), Full: true));
	}

	[Fact]
	public void PlanShouldNotStartBeforeFrom()
	{
		// Arrange / Act
		var window = BackfillWindow.Plan(new DateOnly(2026, 11, 20), new DateOnly(2026, 12, 6));

		// Assert
		window.ShouldBe(new SyncWindow(new DateOnly(2026, 11, 20), new DateOnly(2026, 12, 5), Full: true));
	}

	[Fact]
	public void PlanShouldFetchOneDayWhenFromIsTheDayBeforeTheFrontier()
	{
		// Arrange / Act
		var window = BackfillWindow.Plan(new DateOnly(2026, 12, 5), new DateOnly(2026, 12, 6));

		// Assert
		window.ShouldBe(new SyncWindow(new DateOnly(2026, 12, 5), new DateOnly(2026, 12, 5), Full: true));
	}

	[Fact]
	public void PlanShouldBeNullWhenNothingIsLeft()
	{
		// Arrange / Act / Assert
		BackfillWindow.Plan(new DateOnly(2026, 12, 6), new DateOnly(2026, 12, 6)).ShouldBeNull();
		BackfillWindow.Plan(new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 6)).ShouldBeNull();
	}

	[Fact]
	public void FrontierShouldTakeTheOlderDay()
	{
		// Arrange / Act / Assert
		BackfillWindow.Frontier(Today, new DateOnly(2026, 12, 6), new BackfillProgress(new DateOnly(2026, 11, 6), null)).ShouldBe(new DateOnly(2026, 11, 6));
		BackfillWindow.Frontier(Today, new DateOnly(2026, 10, 1), new BackfillProgress(new DateOnly(2026, 11, 6), null)).ShouldBe(new DateOnly(2026, 10, 1));
		BackfillWindow.Frontier(Today, new DateOnly(2026, 12, 6), new BackfillProgress(null, null)).ShouldBe(new DateOnly(2026, 12, 6));
		BackfillWindow.Frontier(Today, null, new BackfillProgress(new DateOnly(2026, 11, 6), null)).ShouldBe(new DateOnly(2026, 11, 6));
	}

	[Fact]
	public void FrontierShouldRetryTheWindowOfAFailedBackfill()
	{
		// Arrange / Act / Assert
		BackfillWindow.Frontier(Today, new DateOnly(2026, 12, 5), new BackfillProgress(null, new DateOnly(2026, 12, 5))).ShouldBe(new DateOnly(2026, 12, 6));
	}

	[Fact]
	public void FrontierShouldBeTheFirstWindowDayWithNoHistory()
	{
		// Arrange / Act / Assert
		BackfillWindow.Frontier(Today, null, new BackfillProgress(null, null)).ShouldBe(new DateOnly(2026, 10, 11));
	}

	[Fact]
	public void EarliestShouldBeFiveYearsBack()
	{
		// Arrange / Act / Assert
		BackfillWindow.Earliest(Today).ShouldBe(new DateOnly(2021, 12, 9));
		BackfillWindow.Earliest(new DateOnly(2028, 2, 29)).ShouldBe(new DateOnly(2023, 2, 28));
	}
}
