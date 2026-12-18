using Autonomics.Analytics.Hypotheses;
using Autonomics.Analytics.Rollups;
using Autonomics.Models;

using Shouldly;

using Xunit;

namespace Autonomics.Analytics.Tests;

/// <summary>
/// The dense Monday-Sunday weeks the hypothesis engine reads, built from daily wellness and body readings;
/// every expected value is hand-derived (the brief's worked weeks).
/// </summary>
public sealed class HypothesisWeeksTests
{
	[Fact]
	public void BuildShouldSplitWeeksOnMonday()
	{
		// Arrange: Sunday 2026-01-04 and Monday 2026-01-05 are one day apart and land in different weeks.
		var wellness = new[]
		{
			new WellnessDay { Date = new DateOnly(2026, 1, 4), HrvLastNightMs = 40 },
			new WellnessDay { Date = new DateOnly(2026, 1, 5), HrvLastNightMs = 60 },
		};

		// Act
		var weeks = HypothesisWeeks.Build(wellness, []);

		// Assert
		weeks.Count.ShouldBe(2);
		weeks[0].WeekStart.ShouldBe(new DateOnly(2025, 12, 29));
		weeks[0].HrvLastNightMs.ShouldBe(40.0);
		weeks[1].WeekStart.ShouldBe(new DateOnly(2026, 1, 5));
		weeks[1].HrvLastNightMs.ShouldBe(60.0);
	}

	[Fact]
	public void BuildShouldListEmptyWeeksBetweenData()
	{
		// Arrange
		var wellness = new[]
		{
			new WellnessDay { Date = new DateOnly(2026, 1, 5), Steps = 1000 },
			new WellnessDay { Date = new DateOnly(2026, 1, 19), Steps = 2000 },
		};

		// Act
		var weeks = HypothesisWeeks.Build(wellness, []);

		// Assert
		weeks.Count.ShouldBe(3);
		weeks[0].WeekStart.ShouldBe(new DateOnly(2026, 1, 5));
		weeks[0].Steps.ShouldBe(1000.0);
		weeks[1].WeekStart.ShouldBe(new DateOnly(2026, 1, 12));
		weeks[1].Vo2Max.ShouldBeNull();
		weeks[1].RestingHrBpm.ShouldBeNull();
		weeks[1].HrvLastNightMs.ShouldBeNull();
		weeks[1].SleepScore.ShouldBeNull();
		weeks[1].SleepDurationHours.ShouldBeNull();
		weeks[1].StressAvg.ShouldBeNull();
		weeks[1].LoadAerobicLow.ShouldBeNull();
		weeks[1].LoadAerobicHigh.ShouldBeNull();
		weeks[1].LoadAnaerobic.ShouldBeNull();
		weeks[1].Acwr.ShouldBeNull();
		weeks[1].Steps.ShouldBeNull();
		weeks[1].WeightKg.ShouldBeNull();
		weeks[1].BodyFatPercent.ShouldBeNull();
		weeks[2].WeekStart.ShouldBe(new DateOnly(2026, 1, 19));
		weeks[2].Steps.ShouldBe(2000.0);
	}

	[Fact]
	public void BuildShouldAverageOnlyTheDaysWithAValue()
	{
		// Arrange: 0 is a value (stress), a missing day is skipped (HRV), ACWR averages over the two days that have one.
		var wellness = new[]
		{
			new WellnessDay { Date = new DateOnly(2026, 1, 5), HrvLastNightMs = 40, StressAvg = 0, Acwr = 1.1m },
			new WellnessDay { Date = new DateOnly(2026, 1, 6), HrvLastNightMs = null, StressAvg = 20, Acwr = 1.3m },
			new WellnessDay { Date = new DateOnly(2026, 1, 7), HrvLastNightMs = 50 },
		};

		// Act
		var week = HypothesisWeeks.Build(wellness, []).Single();

		// Assert
		week.HrvLastNightMs.ShouldBe(45.0);
		week.StressAvg.ShouldBe(10.0);
		week.Acwr.ShouldBe(1.2);
	}

	[Fact]
	public void BuildShouldAverageSleepDurationIntoHours()
	{
		// Arrange: 25200 s (7 h) and 28800 s (8 h) average to 7.5 h; a day without sleep_s is skipped.
		var wellness = new[]
		{
			new WellnessDay { Date = new DateOnly(2026, 1, 5), SleepS = 25200 },
			new WellnessDay { Date = new DateOnly(2026, 1, 6), SleepS = 28800 },
			new WellnessDay { Date = new DateOnly(2026, 1, 7) },
		};

		// Act
		var week = HypothesisWeeks.Build(wellness, []).Single();

		// Assert
		week.SleepDurationHours.ShouldBe(7.5);
	}

	[Fact]
	public void BuildShouldSumStepsAndLeaveThemNullWithoutAnyDay()
	{
		// Arrange
		var wellness = new[]
		{
			new WellnessDay { Date = new DateOnly(2026, 1, 5), Steps = 1000 },
			new WellnessDay { Date = new DateOnly(2026, 1, 6), Steps = 2500 },
			new WellnessDay { Date = new DateOnly(2026, 1, 13) },
		};

		// Act
		var weeks = HypothesisWeeks.Build(wellness, []);

		// Assert
		weeks[0].Steps.ShouldBe(3500.0);
		weeks[1].WeekStart.ShouldBe(new DateOnly(2026, 1, 12));
		weeks[1].Steps.ShouldBeNull();
	}

	[Fact]
	public void BuildShouldTakeTheLatestVo2MaxOfTheWeek()
	{
		// Arrange: newest first; 2026-01-10 has no VO2 max, so 2026-01-08 is the latest day that has one.
		var wellness = new[]
		{
			new WellnessDay { Date = new DateOnly(2026, 1, 10) },
			new WellnessDay { Date = new DateOnly(2026, 1, 8), Vo2Max = 50.4m },
			new WellnessDay { Date = new DateOnly(2026, 1, 5), Vo2Max = 50.1m },
		};

		// Act
		var week = HypothesisWeeks.Build(wellness, []).Single();

		// Assert
		week.Vo2Max.ShouldBe(50.4);
	}

	[Fact]
	public void BuildShouldTakeTheLastScaleValuesOfTheWeek()
	{
		// Arrange: each column takes its own last value over the readings ordered by time then seq; the tape
		// reading carries neither weight nor body fat, so it never wins a column.
		var body = new[]
		{
			new BodyReading(new DateOnly(2026, 1, 6), new DateTime(2026, 1, 6, 8, 0, 0), 0, new WeeklyBodyDto { WeightKg = 80.0m, BodyFatPercent = 20.0m }),
			new BodyReading(new DateOnly(2026, 1, 9), new DateTime(2026, 1, 9, 7, 0, 0), 0, new WeeklyBodyDto { WeightKg = 79.5m }),
			new BodyReading(new DateOnly(2026, 1, 9), new DateTime(2026, 1, 9, 7, 0, 0), 1, new WeeklyBodyDto { WeightKg = 79.4m }),
			new BodyReading(new DateOnly(2026, 1, 10), new DateTime(2026, 1, 10, 9, 0, 0), 0, new WeeklyBodyDto { WaistCm = 85m }),
		};

		// Act
		var weeks = HypothesisWeeks.Build([], body);

		// Assert
		weeks.Count.ShouldBe(1);
		weeks[0].WeekStart.ShouldBe(new DateOnly(2026, 1, 5));
		weeks[0].WeightKg.ShouldBe(79.4);
		weeks[0].BodyFatPercent.ShouldBe(20.0);
	}

	[Fact]
	public void BuildShouldReturnNoWeeksWithoutData()
	{
		// Arrange / Act / Assert
		HypothesisWeeks.Build([], []).ShouldBeEmpty();
	}
}
