using Autonomics.Analytics.Projections;
using Autonomics.Models;

using Shouldly;

using Xunit;

namespace Autonomics.Analytics.Tests;

public sealed class FitIndexSpanSetTests
{
	[Fact]
	public void AddShouldMergeOverlappingAndTouchingIntervalsButNeverAcrossAGap()
	{
		// Arrange
		var set = new FitIndexSpanSet();

		// Act
		set.Add(Span(5, 7));
		set.Add(Span(1, 2));
		set.Add(Span(2, 3));
		var tick = Span(3, 3).Last.AddTicks(10);
		set.Add(new FitIndexSpan(tick, tick));

		// Assert
		set.Spans.ShouldBe([Span(1, 3), new FitIndexSpan(tick, tick), Span(5, 7)]);
	}

	[Fact]
	public void AddShouldSwallowEveryIntervalABridgeCovers()
	{
		// Arrange
		var set = new FitIndexSpanSet();
		set.Add(Span(1, 2));
		set.Add(Span(4, 5));
		set.Add(Span(7, 8));

		// Act
		set.Add(Span(2, 7));

		// Assert
		set.Spans.ShouldBe([Span(1, 8)]);
	}

	[Fact]
	public void CoversShouldNeedOneIntervalAndContainsShouldMissOneTickOutside()
	{
		// Arrange
		var set = new FitIndexSpanSet();
		set.Add(Span(1, 3));
		set.Add(Span(5, 6));

		// Act / Assert
		set.Covers(Span(2, 3)).ShouldBeTrue();
		set.Covers(Span(3, 5)).ShouldBeFalse();
		set.Contains(Span(3, 3).Last).ShouldBeTrue();
		set.Contains(Span(3, 3).Last.AddTicks(10)).ShouldBeFalse();
		set.Contains(Span(1, 1).First.AddTicks(-10)).ShouldBeFalse();
		set.Contains(Span(6, 6).Last.AddTicks(10)).ShouldBeFalse();
	}

	[Fact]
	public void NeededIdsShouldSkipFilesInsideNewerSpansAndKeepOneThatOnlyTouchesTheirEdge()
	{
		// Arrange: 7 ends last; 5 (1..10) only touches 7 at day 10, so it is needed; 4 and 1 lie inside 5; 6 has no readings.
		var spans = new[]
		{
			Upload(1, "01", Span(2, 4)),
			Upload(4, "04", Span(8, 9)),
			Upload(5, "05", Span(1, 10)),
			Upload(6, "06", null),
			Upload(7, "07", Span(10, 12)),
		};
		var longer = spans.Append(Upload(9, "09", Span(1, 11))).ToList();

		// Act
		var needed = FitIndexSpanPlanner.NeededIds(spans);
		var withALongerFile = FitIndexSpanPlanner.NeededIds(longer);

		// Assert
		needed.ShouldBe([5L, 7L]);
		withALongerFile.ShouldBe([7L, 9L]);
	}

	private static FitIndexSpan Span(int firstDay, int lastDay) => new(new DateTime(2026, 3, firstDay, 7, 0, 0, DateTimeKind.Unspecified), new DateTime(2026, 3, lastDay, 7, 0, 0, DateTimeKind.Unspecified));

	private static FitIndexUploadSpan Upload(long id, string sha, FitIndexSpan? span) => new(id, FitIndexKind.Scale, sha, span);
}
