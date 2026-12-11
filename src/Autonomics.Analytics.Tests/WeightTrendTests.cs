using System.Globalization;

using Shouldly;

using Xunit;

namespace Autonomics.Analytics.Tests;

public sealed class WeightTrendTests
{
	private static readonly DateTime Start = new(2026, 1, 5, 8, 0, 0, DateTimeKind.Unspecified);

	[Fact]
	public void CalculateShouldStartAtTheFirstReading()
	{
		// Arrange
		var readings = new[] { Reading(Start, 80.4m) };

		// Act
		var trend = WeightTrend.Calculate(readings);

		// Assert
		trend[Start].ShouldBe(80.4m);
	}

	[Fact]
	public void CalculateShouldKeepAConstantWeightConstant()
	{
		// Arrange
		var readings = Enumerable.Range(0, 12).Select(i => Reading(Start.AddDays(i * 3), 77.7m)).ToList();

		// Act
		var trend = WeightTrend.Calculate(readings);

		// Assert
		trend.Values.ShouldAllBe(v => v == 77.7m);
	}

	[Theory]
	[InlineData(14 * 24, "81.00")]
	[InlineData(7 * 24, "80.59")]
	public void CalculateShouldMoveTheTrendByTheTimeDecayedShare(int hours, string expected)
	{
		// Arrange
		var second = Start.AddHours(hours);

		// Act
		var trend = WeightTrend.Calculate([Reading(Start, 80m), Reading(second, 82m)]);

		// Assert
		trend[second].ShouldBe(decimal.Parse(expected, CultureInfo.InvariantCulture));
	}

	[Fact]
	public void CalculateShouldMoveOnlyASmallStepAfterTwelveHours()
	{
		// Arrange
		var second = Start.AddHours(12);

		// Act
		var trend = WeightTrend.Calculate([Reading(Start, 80m), Reading(second, 82m)]);

		// Assert
		trend[second].ShouldBeInRange(80.03m, 80.05m);
	}

	[Fact]
	public void CalculateShouldAverageReadingsOfOneInstant()
	{
		// Arrange
		var readings = new[] { Reading(Start, 80m), Reading(Start, 82m) };

		// Act
		var trend = WeightTrend.Calculate(readings);

		// Assert
		trend.Count.ShouldBe(1);
		trend[Start].ShouldBe(81m);
	}

	[Fact]
	public void CalculateShouldRestartNearTheReadingAfterALongGap()
	{
		// Arrange
		var later = Start.AddDays(140);

		// Act
		var trend = WeightTrend.Calculate([Reading(Start, 80m), Reading(later, 90m)]);

		// Assert
		Math.Abs(trend[later] - 90m).ShouldBeLessThanOrEqualTo(0.01m);
	}

	[Fact]
	public void CalculateShouldLeaveEarlierValuesUnchangedWhenALaterReadingIsAdded()
	{
		// Arrange
		var readings = Series(20).ToList();
		var extended = readings.Append(Reading(Start.AddDays(500), 95m)).ToList();

		// Act
		var before = WeightTrend.Calculate(readings);
		var after = WeightTrend.Calculate(extended);

		// Assert
		foreach (var (instant, value) in before)
		{
			after[instant].ShouldBe(value);
		}
	}

	[Fact]
	public void CalculateShouldGiveTheSameMapForShuffledInput()
	{
		// Arrange
		var readings = Series(30).ToList();
		var shuffled = readings.OrderBy(r => r.MeasuredLocal.Day % 5).ThenByDescending(r => r.MeasuredLocal).ToList();

		// Act
		var ordered = WeightTrend.Calculate(readings);
		var other = WeightTrend.Calculate(shuffled);

		// Assert
		other.OrderBy(p => p.Key).ToList().ShouldBe([.. ordered.OrderBy(p => p.Key)]);
	}

	[Fact]
	public void CalculateShouldRoundHalfAwayFromZeroToTwoDecimals()
	{
		// Arrange: a=0.5 after 14 days, 80 then 80.01 gives the exact midpoint 80.005 which rounds away to 80.01 (banker's rounding would give 80.00)
		var second = Start.AddDays(14);

		// Act
		var trend = WeightTrend.Calculate([Reading(Start, 80m), Reading(second, 80.01m)]);

		// Assert
		trend[second].ShouldBe(80.01m);
	}

	[Fact]
	public void CalculateShouldRoundOnlyTheOutputOfALongHistory()
	{
		// Arrange
		var readings = Series(400).ToList();

		// Act
		var trend = WeightTrend.Calculate(readings);

		// Assert: the unrounded decimal recurrence, rounded once per reading, matches every value
		var running = 0m;
		var previous = Start;
		foreach (var reading in readings.OrderBy(r => r.MeasuredLocal))
		{
			running = reading.MeasuredLocal == readings[0].MeasuredLocal
				? reading.WeightKg
				: running + ((decimal)(1 - Math.Pow(2, -(reading.MeasuredLocal - previous).TotalDays / WeightTrend.HalfLifeDays)) * (reading.WeightKg - running));
			previous = reading.MeasuredLocal;
			trend[reading.MeasuredLocal].ShouldBe(Math.Round(running, 2, MidpointRounding.AwayFromZero));
		}
	}

	private static WeightReading Reading(DateTime at, decimal kg) => new() { MeasuredLocal = at, WeightKg = kg };

	private static IEnumerable<WeightReading> Series(int count) =>
		Enumerable.Range(0, count).Select(i => Reading(Start.AddDays(Offset(i)).AddHours(i % 5), Weight(i)));

	private static int Offset(int i) => (2 * i) + (i % 3);

	private static decimal Weight(int i) => 80m + ((decimal)Math.Sin(i * 0.7) * 1.3m) + (0.11m * (i % 4));
}
