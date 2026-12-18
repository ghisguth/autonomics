using Autonomics.Analytics.Rollups;
using Autonomics.Analytics.Runs;
using Autonomics.Models;

using Shouldly;

using Xunit;

namespace Autonomics.Analytics.Tests;

public sealed class RollupsTests
{
	private static readonly DateOnly Monday = new(2026, 12, 7);
	private static readonly int[] MidpointValues = [0, 0, 0, 1];

	[Fact]
	public void DigestShouldPoolTheLongZ2SessionsOfEveryRoute()
	{
		static RunFacts LongZ2(DateOnly date, string name, int avgHrBpm) => new()
		{
			ActivityId = date.DayNumber,
			StartTimeLocal = date.ToDateTime(new TimeOnly(7, 0)),
			Date = date,
			WorkoutType = "longZ2",
			HrSource = "strap",
			DistanceM = 18000m,
			AvgSpeedMps = 3.0303m,
			AvgHrBpm = avgHrBpm,
			Name = name,
		};

		// Arrange: the baseline week holds one river run and two hill runs, the digest week one of each; two baseline weeks exist.
		var runs = new[]
		{
			LongZ2(new DateOnly(2026, 11, 3), "River bend tuesday", 130),
			LongZ2(new DateOnly(2026, 11, 4), "Hill climb wednesday", 130),
			LongZ2(new DateOnly(2026, 11, 5), "hill loop thursday", 130),
			LongZ2(new DateOnly(2026, 11, 17), "River bend tuesday again", 120),
			LongZ2(new DateOnly(2026, 11, 18), "Hill climb wednesday again", 120),
		};
		var settings = new RunClassificationSettings
		{
			Routes =
			[
				new() { Name = "River bend", NamePattern = @"(?i)\briver\b" },
				new() { Name = "Hills", NamePattern = @"(?i)\bhill\b" },
			],
		};

		var wellness = new[] { new WellnessDay { Date = new DateOnly(2026, 11, 2), Steps = 7 }, new WellnessDay { Date = new DateOnly(2026, 11, 9), Steps = 7 }, new WellnessDay { Date = new DateOnly(2026, 11, 16), Steps = 7 } };

		// Act
		var result = WeeklyRollups.Calculate(new DateOnly(2026, 11, 2), new DateOnly(2026, 11, 22), wellness, [], [], runs, settings);

		// Assert: one route alone would leave a single baseline run, and the digest stays silent.
		result.Digest.ShouldContain(observation => observation.Topic == DigestTopic.LongRun);
	}

	[Theory]
	[InlineData("2026-12-07")]
	[InlineData("2026-12-08")]
	[InlineData("2026-12-09")]
	[InlineData("2026-12-10")]
	[InlineData("2026-12-11")]
	[InlineData("2026-12-12")]
	[InlineData("2026-12-13")]
	public void WeekStartShouldBeTheMondayOfEveryWeekdayIncludingSunday(string day)
	{
		// Arrange / Act / Assert
		WeeklyRollups.WeekStart(DateOnly.Parse(day, System.Globalization.CultureInfo.InvariantCulture)).ShouldBe(Monday);
	}

	[Fact]
	public void WeekStartShouldPutTheSundayBeforeAMondayInTheWeekBefore()
	{
		// Arrange / Act / Assert
		WeeklyRollups.WeekStart(new DateOnly(2026, 12, 6)).ShouldBe(new DateOnly(2026, 11, 30));
	}

	[Theory]
	[InlineData("trail_running", "trail", ActivityKind.Run)]
	[InlineData("running", "longZ2", ActivityKind.Run)]
	[InlineData("treadmill_running", "other", ActivityKind.Run)]
	[InlineData("strength_training", null, ActivityKind.Strength)]
	[InlineData("lap_swimming", null, ActivityKind.Swim)]
	[InlineData("hiking", null, ActivityKind.Other)]
	[InlineData("walking", null, ActivityKind.Other)]
	[InlineData("running", null, ActivityKind.Other)]
	[InlineData(null, null, ActivityKind.Other)]
	[InlineData(null, "other", ActivityKind.Run)]
	public void ActivityKindsShouldTakeRunsFromTheWorkoutTypeAndTheRestFromTheTypeKey(string? typeKey, string? workoutType, ActivityKind expected)
	{
		// Arrange / Act / Assert
		ActivityKinds.Of(typeKey, workoutType).ShouldBe(expected);
	}

	[Fact]
	public void WeeklyShouldClipTheFirstAndLastWeekAndListEveryMondayInBetween()
	{
		// Arrange
		var from = new DateOnly(2026, 8, 14);
		var to = new DateOnly(2026, 11, 18);

		// Act
		var result = WeeklyRollups.Calculate(from, to, [], [], [], []);

		// Assert
		result.From.ShouldBe(from);
		result.To.ShouldBe(to);
		result.Weeks.Count.ShouldBe(15);
		result.Weeks.Select(w => w.WeekStart).ShouldBe(Enumerable.Range(0, 15).Select(i => new DateOnly(2026, 8, 10).AddDays(7 * i)));
		var first = result.Weeks[0];
		(first.From, first.To, first.Days).ShouldBe((from, new DateOnly(2026, 8, 16), 3));
		var middle = result.Weeks[7];
		(middle.From, middle.To, middle.Days).ShouldBe((middle.WeekStart, middle.WeekStart.AddDays(6), 7));
		var last = result.Weeks[14];
		(last.WeekStart, last.From, last.To, last.Days).ShouldBe((new DateOnly(2026, 11, 16), new DateOnly(2026, 11, 16), to, 3));
	}

	[Fact]
	public void WeeklyShouldEndTheLastWeekOnASundayRangeEnd()
	{
		// Arrange / Act
		var result = WeeklyRollups.Calculate(Monday, new DateOnly(2026, 12, 13), [], [], [], []);

		// Assert
		result.Weeks.Count.ShouldBe(1);
		(result.Weeks[0].From, result.Weeks[0].To, result.Weeks[0].Days).ShouldBe((Monday, new DateOnly(2026, 12, 13), 7));
	}

	[Fact]
	public void WeeklyShouldListTheLastWeekOfARangeThatEndsOnAMonday()
	{
		// Arrange
		var wellness = new[] { new WellnessDay { Date = Monday.AddDays(7), Steps = 7 } };

		// Act
		var result = WeeklyRollups.Calculate(Monday, Monday.AddDays(7), wellness, [], [], []);

		// Assert
		result.Weeks.Select(w => (w.WeekStart, w.From, w.To, w.Days, w.DaysWithData)).ShouldBe([(Monday, Monday, Monday.AddDays(6), 7, 0), (Monday.AddDays(7), Monday.AddDays(7), Monday.AddDays(7), 1, 1)]);
		result.Weeks[1].Wellness.Steps.ShouldBe(7m);
	}

	[Fact]
	public void WeeklyShouldMapEveryWellnessColumnToItsOwnMember()
	{
		// Arrange: one distinct value per column, so a swapped mapping shows
		var day = new WellnessDay
		{
			Date = Monday,
			RestingHrBpm = 41,
			HrvLastNightMs = 52,
			StressAvg = 23,
			SleepScore = 64,
			ReadinessScore = 35,
			BodyBatteryCharged = 76,
			BodyBatteryDrained = 87,
			LoadAerobicLow = 18.5m,
			LoadAerobicHigh = 29.5m,
			LoadAnaerobic = 10.5m,
			Steps = 1201,
			ActiveKcal = 302,
			VigorousMinutes = 43,
			SleepS = 25204,
			Vo2Max = 50.5m,
		};

		// Act
		var wellness = WeeklyRollups.Calculate(Monday, Monday.AddDays(6), [day], [], [], []).Weeks.Single().Wellness;

		// Assert
		wellness.ShouldBeEquivalentTo(new WeeklyWellnessDto
		{
			RestingHrBpm = 41,
			HrvLastNightMs = 52,
			StressAvg = 23,
			SleepScore = 64,
			ReadinessScore = 35,
			BodyBatteryCharged = 76,
			BodyBatteryDrained = 87,
			LoadAerobicLow = 18.5m,
			LoadAerobicHigh = 29.5m,
			LoadAnaerobic = 10.5m,
			Steps = 1201,
			ActiveKcal = 302,
			VigorousMinutes = 43,
			SleepS = 25204,
			Vo2Max = 50.5m,
		});
	}

	[Fact]
	public void WeeklyShouldMapEveryBodyColumnToItsOwnMember()
	{
		// Arrange: each property of the DTO gets its own value
		var values = new WeeklyBodyDto
		{
			WeightKg = 1.5m,
			Bmi = 3m,
			BodyFatPercent = 4.5m,
			FatFreeKg = 6m,
			SubcutaneousFatPercent = 7.5m,
			VisceralFat = 9m,
			BodyWaterPercent = 10.5m,
			SkeletalMusclePercent = 12m,
			MuscleMassKg = 13.5m,
			BoneMassKg = 15m,
			ProteinPercent = 16.5m,
			BmrKcal = 18m,
			MetabolicAge = 19.5m,
			NeckCm = 21m,
			ShoulderCm = 22.5m,
			ChestCm = 24m,
			WaistCm = 25.5m,
			AbdomenCm = 27m,
			HipCm = 28.5m,
			BicepsLeftCm = 30m,
			BicepsRightCm = 31.5m,
			ThighLeftCm = 33m,
			ThighRightCm = 34.5m,
			CalfLeftCm = 36m,
			CalfRightCm = 37.5m,
			WaistHipRatio = 39m,
		};

		// Act
		var body = WeeklyRollups.Calculate(Monday, Monday.AddDays(6), [], [], [Reading(Monday, 8, 0, values)], []).Weeks.Single().Body;

		// Assert
		typeof(WeeklyBodyDto).GetProperties().Select(p => p.GetValue(values)).Distinct().Count().ShouldBe(26);
		body.ShouldBeEquivalentTo(values);
	}

	[Fact]
	public void WeeklyShouldHandleARangeThatEndsOnTheLastDayTheTypeCanHold()
	{
		// Arrange
		var from = new DateOnly(9999, 12, 27);

		// Act
		var result = WeeklyRollups.Calculate(from, DateOnly.MaxValue, [], [], [], []);

		// Assert
		result.Weeks.Select(w => (w.WeekStart, w.From, w.To)).ShouldBe([(new DateOnly(9999, 12, 27), from, DateOnly.MaxValue)]);
	}

	[Fact]
	public void WeeklyShouldListAnEmptyWeekInTheMiddleWithNullsAndZeros()
	{
		// Arrange
		var wellness = new[]
		{
			new WellnessDay { Date = Monday, RestingHrBpm = 50, Steps = 1000 },
			new WellnessDay { Date = Monday.AddDays(14), RestingHrBpm = 46, Steps = 2000 },
		};
		var activities = new[] { Run(Monday, 5000, 1500, 1400, 40) };

		// Act
		var result = WeeklyRollups.Calculate(Monday, Monday.AddDays(20), wellness, activities, [], []);

		// Assert
		result.Weeks.Count.ShouldBe(3);
		var empty = result.Weeks[1];
		empty.WeekStart.ShouldBe(Monday.AddDays(7));
		empty.DaysWithData.ShouldBe(0);
		empty.Wellness.RestingHrBpm.ShouldBeNull();
		empty.Wellness.Steps.ShouldBeNull();
		empty.Wellness.Vo2Max.ShouldBeNull();
		empty.Body.WeightKg.ShouldBeNull();
		(empty.Training.RunSessions, empty.Training.RunDistanceKm, empty.Training.RunTimeS, empty.Training.StrengthSessions, empty.Training.SwimSessions, empty.Training.SwimDistanceM, empty.Training.TotalLoad)
			.ShouldBe((0, 0m, 0m, 0, 0, 0m, 0m));
		result.Weeks[0].Training.RunSessions.ShouldBe(1);
		result.Weeks[2].Training.RunSessions.ShouldBe(0);
	}

	[Fact]
	public void WeeklyShouldListAWeekThatHasActivitiesButNoDailyRow()
	{
		// Arrange
		var activities = new[] { Run(Monday.AddDays(2), 10000, 3000, 3000, 80) };

		// Act
		var week = WeeklyRollups.Calculate(Monday, Monday.AddDays(6), [], activities, [], []).Weeks.Single();

		// Assert
		week.DaysWithData.ShouldBe(0);
		week.Wellness.RestingHrBpm.ShouldBeNull();
		week.Training.RunSessions.ShouldBe(1);
		week.Training.RunDistanceKm.ShouldBe(10m);
	}

	[Fact]
	public void WeeklyShouldReturnNullForAnAllNullSumAndKeepARealZero()
	{
		// Arrange
		var wellness = new[]
		{
			new WellnessDay { Date = Monday, Steps = 0, SleepS = null, VigorousMinutes = 30, ActiveKcal = 100.5m },
			new WellnessDay { Date = Monday.AddDays(1), Steps = null, SleepS = null, VigorousMinutes = 15, ActiveKcal = 200.4m },
		};

		// Act
		var week = WeeklyRollups.Calculate(Monday, Monday.AddDays(6), wellness, [], [], []).Weeks.Single();

		// Assert
		week.Wellness.Steps.ShouldBe(0m);
		week.Wellness.SleepS.ShouldBeNull();
		week.Wellness.VigorousMinutes.ShouldBe(45m);
		week.Wellness.ActiveKcal.ShouldBe(301m);
		week.DaysWithData.ShouldBe(2);
	}

	[Fact]
	public void WeeklyShouldMeanOverTheDaysThatHaveAValueAndTakeTheLastVo2Max()
	{
		// Arrange
		var wellness = new[]
		{
			new WellnessDay { Date = Monday, HrvLastNightMs = 60, Vo2Max = 51.0m, BodyBatteryCharged = 70 },
			new WellnessDay { Date = Monday.AddDays(1), HrvLastNightMs = null, Vo2Max = 50.6m },
			new WellnessDay { Date = Monday.AddDays(2), HrvLastNightMs = 61, Vo2Max = null },
		};

		// Act
		var wellnessOfWeek = WeeklyRollups.Calculate(Monday, Monday.AddDays(6), wellness, [], [], []).Weeks.Single().Wellness;

		// Assert
		wellnessOfWeek.HrvLastNightMs.ShouldBe(60.5m);
		wellnessOfWeek.Vo2Max.ShouldBe(50.6m);
		wellnessOfWeek.BodyBatteryCharged.ShouldBe(70m);
		wellnessOfWeek.StressAvg.ShouldBeNull();
	}

	[Fact]
	public void MeansShouldRoundAMidpointAwayFromZero()
	{
		// Arrange
		var wellness = MidpointValues.Select((v, i) => new WellnessDay { Date = Monday.AddDays(i), RestingHrBpm = v });

		// Act
		var week = WeeklyRollups.Calculate(Monday, Monday.AddDays(6), wellness, [], [], []).Weeks.Single();

		// Assert
		week.Wellness.RestingHrBpm.ShouldBe(0.3m);
	}

	[Fact]
	public void TrainingShouldFallBackToDurationWhenMovingTimeIsMissing()
	{
		// Arrange
		var activities = new[] { Run(Monday, 5000, 700, 600, 30), Run(Monday.AddDays(1), 4000, 300, null, 20), Run(Monday.AddDays(2), 3000, null, null, null) };

		// Act
		var training = WeeklyRollups.Calculate(Monday, Monday.AddDays(6), [], activities, [], []).Weeks.Single().Training;

		// Assert
		training.RunTimeS.ShouldBe(900m);
		training.RunSessions.ShouldBe(3);
		training.RunDistanceKm.ShouldBe(12m);
		training.TotalLoad.ShouldBe(50m);
	}

	[Fact]
	public void TrainingShouldFallBackToDurationWhenMovingTimeIsZero()
	{
		// Arrange
		var activities = new[] { Run(Monday, 5000, 700, 0, 30) };

		// Act
		var training = WeeklyRollups.Calculate(Monday, Monday.AddDays(6), [], activities, [], []).Weeks.Single().Training;

		// Assert
		training.RunTimeS.ShouldBe(700m);
		training.RunSessions.ShouldBe(1);
	}

	[Fact]
	public void TrainingShouldRoundKilometresToTwoDecimalsAwayFromZero()
	{
		// Arrange
		var activities = new[] { Run(Monday, 1005, 400, 400, 10.05m) };

		// Act
		var training = WeeklyRollups.Calculate(Monday, Monday.AddDays(6), [], activities, [], []).Weeks.Single().Training;

		// Assert
		training.RunDistanceKm.ShouldBe(1.01m);
		training.TotalLoad.ShouldBe(10.1m);
	}

	[Fact]
	public void TrainingShouldCountEachKindAndSumTheLoadOverEveryActivity()
	{
		// Arrange
		var activities = new[]
		{
			Run(Monday, 5000, 1500, 1400, 40),
			new ActivityFacts { Date = Monday, TypeKey = "strength_training", DistanceM = 0, DurationS = 3000, TrainingLoad = 25 },
			new ActivityFacts { Date = Monday.AddDays(1), TypeKey = "lap_swimming", DistanceM = 1500.4m, DurationS = 2000, TrainingLoad = 12 },
			new ActivityFacts { Date = Monday.AddDays(2), TypeKey = "hiking", DistanceM = 8000, DurationS = 9000, TrainingLoad = 60 },
			new ActivityFacts { Date = Monday.AddDays(3), TypeKey = null, TrainingLoad = null },
			Run(Monday.AddDays(7), 9000, 1, 1, 99),
		};

		// Act
		var training = WeeklyRollups.Calculate(Monday, Monday.AddDays(6), [], activities, [], []).Weeks.Single().Training;

		// Assert
		(training.RunSessions, training.StrengthSessions, training.SwimSessions).ShouldBe((1, 1, 1));
		training.SwimDistanceM.ShouldBe(1500m);
		training.RunDistanceKm.ShouldBe(5m);
		training.TotalLoad.ShouldBe(137m);
	}

	[Fact]
	public void BodyShouldTakeEachColumnsLastValueByReadingTimeThenSeqRegardlessOfInputOrder()
	{
		// Arrange
		var readings = new[]
		{
			Reading(Monday.AddDays(1), 7, 0, new WeeklyBodyDto { WaistCm = 90m }),
			Reading(Monday, 8, 1, new WeeklyBodyDto { WeightKg = 79.0m }),
			Reading(Monday, 8, 0, new WeeklyBodyDto { WeightKg = 80.0m, BodyFatPercent = 20.0m }),
			Reading(Monday.AddDays(8), 8, 0, new WeeklyBodyDto { WeightKg = 70.0m }),
		};

		// Act
		var body = WeeklyRollups.Calculate(Monday, Monday.AddDays(6), [], [], readings, []).Weeks.Single().Body;

		// Assert
		body.WeightKg.ShouldBe(79.0m);
		body.BodyFatPercent.ShouldBe(20.0m);
		body.WaistCm.ShouldBe(90m);
		body.Bmi.ShouldBeNull();
	}

	[Fact]
	public void BodyShouldPreferALaterReadingTimeOverAHigherSeq()
	{
		// Arrange
		var readings = new[]
		{
			Reading(Monday, 8, 3, new WeeklyBodyDto { WeightKg = 79.0m }),
			Reading(Monday.AddDays(1), 7, 0, new WeeklyBodyDto { WeightKg = 78.5m }),
		};

		// Act
		var body = WeeklyRollups.Calculate(Monday, Monday.AddDays(6), [], [], readings, []).Weeks.Single().Body;

		// Assert
		body.WeightKg.ShouldBe(78.5m);
	}

	[Fact]
	public void SummaryShouldTakeTheFirstAndLatestVo2MaxSkippingMissingDays()
	{
		// Arrange
		var d = new DateOnly(2026, 12, 1);
		var wellness = new[]
		{
			new WellnessDay { Date = d, Vo2Max = null },
			new WellnessDay { Date = d.AddDays(1), Vo2Max = 51.0m },
			new WellnessDay { Date = d.AddDays(2), Vo2Max = null },
			new WellnessDay { Date = d.AddDays(4), Vo2Max = 50.4m },
			new WellnessDay { Date = d.AddDays(5), Vo2Max = null },
		};

		// Act
		var vo2 = SummaryCalculator.Calculate(d, d.AddDays(5), wellness, []).Vo2Max;

		// Assert
		(vo2.First, vo2.FirstDate, vo2.Latest, vo2.LatestDate, vo2.Change).ShouldBe((51.0m, d.AddDays(1), 50.4m, d.AddDays(4), -0.6m));
	}

	[Fact]
	public void SummaryShouldBeNullWithoutAVo2MaxReading()
	{
		// Arrange / Act
		var summary = SummaryCalculator.Calculate(Monday, Monday.AddDays(2), [new WellnessDay { Date = Monday }], []);

		// Assert
		(summary.Vo2Max.First, summary.Vo2Max.FirstDate, summary.Vo2Max.Latest, summary.Vo2Max.LatestDate, summary.Vo2Max.Change).ShouldBe((null, null, null, null, null));
		summary.HrvLastNightMsAvg.ShouldBeNull();
		summary.DaysWithData.ShouldBe(1);
		summary.Days.ShouldBe(3);
	}

	[Fact]
	public void SummaryShouldAverageNonNullValuesCountInclusivelyAndIgnoreRowsOutsideTheRange()
	{
		// Arrange
		var wellness = new[]
		{
			new WellnessDay { Date = Monday.AddDays(-1), SleepScore = 10 },
			new WellnessDay { Date = Monday, SleepScore = 60, StressAvg = 20, ReadinessScore = 25, RestingHrBpm = 44 },
			new WellnessDay { Date = Monday.AddDays(1), SleepScore = null, StressAvg = 31, ReadinessScore = 26, RestingHrBpm = 45 },
			new WellnessDay { Date = Monday.AddDays(2), SleepScore = 61, StressAvg = 30, ReadinessScore = null, RestingHrBpm = null, HrvLastNightMs = 62 },
			new WellnessDay { Date = Monday.AddDays(3), SleepScore = 99 },
		};
		var activities = new[]
		{
			Run(Monday.AddDays(-1), 1000, 1, 1, 500),
			Run(Monday, 5000, 1500, 1400, 40),
			Run(Monday.AddDays(2), 7000, 2000, null, 55.5m),
			new ActivityFacts { Date = Monday.AddDays(2), TypeKey = "strength_training", TrainingLoad = 20 },
			new ActivityFacts { Date = Monday.AddDays(2), TypeKey = "hiking", TrainingLoad = 10 },
			Run(Monday.AddDays(3), 1000, 1, 1, 500),
		};

		// Act
		var summary = SummaryCalculator.Calculate(Monday, Monday.AddDays(2), wellness, activities);

		// Assert
		summary.DaysWithData.ShouldBe(3);
		summary.SleepScoreAvg.ShouldBe(60.5m);
		summary.StressAvg.ShouldBe(27m);
		summary.ReadinessScoreAvg.ShouldBe(25.5m);
		summary.RestingHrBpmAvg.ShouldBe(44.5m);
		summary.HrvLastNightMsAvg.ShouldBe(62m);
		(summary.RunSessions, summary.RunDistanceKm, summary.RunTimeS, summary.StrengthSessions, summary.SwimSessions, summary.TotalLoad).ShouldBe((2, 12m, 3400m, 1, 0, 125.5m));
		summary.TrainingCalendar.ShouldBeNull();
	}

	[Fact]
	public void SummaryShouldResolveTheTrainingCalendarOnTheRangeEnd()
	{
		// Arrange: the block starts 21 days before Monday, so the range end (Monday + 6) is week 4, a deload week
		var retest = Monday.AddDays(20);
		var calendar = new TrainingCalendarSettings { Blocks = [new TrainingBlockSetting { Name = "Spring base", StartDate = Monday.AddDays(-21), EndDate = Monday.AddDays(20), RetestDate = retest }] };

		// Act
		var summary = SummaryCalculator.Calculate(Monday, Monday.AddDays(6), [], [], calendar);

		// Assert
		summary.TrainingCalendar.ShouldNotBeNull();
		(summary.TrainingCalendar.BlockName, summary.TrainingCalendar.WeekNumber, summary.TrainingCalendar.WeekType, summary.TrainingCalendar.RetestDate, summary.TrainingCalendar.DaysUntilRetest).ShouldBe(("Spring base", 4, TrainingWeekType.Deload, retest, 14));
	}

	[Fact]
	public void SummaryShouldCarryNoTrainingCalendarWhenNoBlockCoversTheRangeEnd()
	{
		// Arrange
		var calendar = new TrainingCalendarSettings { Blocks = [new TrainingBlockSetting { Name = "Later", StartDate = Monday.AddDays(30), EndDate = Monday.AddDays(60) }] };

		// Act
		var summary = SummaryCalculator.Calculate(Monday, Monday.AddDays(2), [new WellnessDay { Date = Monday }], [], calendar);

		// Assert
		summary.TrainingCalendar.ShouldBeNull();
	}

	[Fact]
	public void WeeklyShouldFillTheDigestWeekStartAndTheDigest()
	{
		// Arrange: four full weeks, four wellness days each; the last week's HRV is 20 % above the others
		var from = Monday;
		var to = Monday.AddDays(27);
		var wellness = new List<WellnessDay>();
		foreach (var monday in new[] { Monday, Monday.AddDays(7), Monday.AddDays(14), Monday.AddDays(21) })
		{
			for (var i = 0; i < 4; i++)
			{
				wellness.Add(new WellnessDay { Date = monday.AddDays(i), HrvLastNightMs = monday == Monday.AddDays(21) ? 60 : 50 });
			}
		}

		// Act
		var result = WeeklyRollups.Calculate(from, to, wellness, [], [], []);

		// Assert
		result.DigestWeekStart.ShouldBe(Monday.AddDays(21));
		var observation = result.Digest.ShouldHaveSingleItem();
		observation.Topic.ShouldBe(DigestTopic.Hrv);
		observation.Text.ShouldBe("HRV averaged 60.0 ms, 20% above the previous 3 weeks (50.0 ms)");
		observation.Value.ShouldBe(60m);
		observation.Baseline.ShouldBe(50m);
	}

	[Fact]
	public void WeeklyShouldLetALongZ2RunReachTheDigest()
	{
		// Arrange: six full weeks, each with a body reading so none is empty (the digest skips empty weeks);
		// one long-Z2 run in W and two matched ones in the baseline weeks
		var body = new[] { new DateOnly(2026, 11, 2), new DateOnly(2026, 11, 9), new DateOnly(2026, 11, 16), new DateOnly(2026, 11, 23), new DateOnly(2026, 11, 30), new DateOnly(2026, 12, 7) }
			.Select(monday => Reading(monday, 8, 0, new WeeklyBodyDto { WeightKg = 80m }))
			.ToList();
		var runs = new[]
		{
			LongZ2(1, new DateOnly(2026, 12, 8), 21000, 2.2m, 126),
			LongZ2(2, new DateOnly(2026, 11, 24), 20500, 2.17m, 130),
			LongZ2(3, new DateOnly(2026, 11, 17), 21500, 2.15m, 132),
		};

		// Act
		var result = WeeklyRollups.Calculate(new DateOnly(2026, 11, 2), new DateOnly(2026, 12, 13), [], [], body, runs);

		// Assert
		var observation = result.Digest.ShouldHaveSingleItem();
		observation.Topic.ShouldBe(DigestTopic.LongRun);
		observation.Value.ShouldBe(1.048m);
		observation.Baseline.ShouldBe(0.989m);
	}

	[Fact]
	public void AdherenceShouldScoreQualityCompliantLongRunsAndStrengthForAFullWeek()
	{
		// Arrange: one week with a threshold run, a compliant long run, a Z4-heavy long run, a base run and 2 strength sessions.
		var runs = new[]
		{
			TypedRun(1, new DateOnly(2026, 12, 9), "threshold"),
			TypedRun(2, new DateOnly(2026, 12, 10), "baseRecovery"),
			LongZ2(3, new DateOnly(2026, 12, 12), 20000, 2.5m, 120),
			LongZ2(4, new DateOnly(2026, 12, 13), 20000, 2.5m, 150, z4S: 20 * 60),
		};
		var activities = new[] { Strength(new DateOnly(2026, 12, 7)), Strength(new DateOnly(2026, 12, 10)) };

		// Act
		var result = WeeklyRollups.Calculate(new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 13), [], activities, [], runs, null, null, new DateOnly(2026, 12, 17));

		// Assert: the Z4-heavy long run counts as a long run but not as compliant; every default slot is met.
		var adherence = result.Weeks.ShouldHaveSingleItem().Adherence.ShouldNotBeNull();
		(adherence.QualityRuns, adherence.PlannedQualityRuns, adherence.LongRuns, adherence.CompliantLongRuns, adherence.PlannedLongRuns).ShouldBe((1, 1, 2, 1, 1));
		(adherence.StrengthSessions, adherence.PlannedStrengthMin, adherence.PlannedStrengthSessions, adherence.SlotsMet, adherence.SlotsTotal).ShouldBe((2, 2, 3, 3, 3));
	}

	[Fact]
	public void AdherenceShouldCountANonCompliantLongRunAgainstTheTemplate()
	{
		// Arrange: only a Z4-heavy long run and 2 strength sessions: the long and quality slots miss, strength meets.
		var runs = new[] { LongZ2(1, new DateOnly(2026, 12, 8), 20000, 2.5m, 120, z4S: 30 * 60) };
		var activities = new[] { Strength(new DateOnly(2026, 12, 7)), Strength(new DateOnly(2026, 12, 9)) };

		// Act
		var result = WeeklyRollups.Calculate(new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 13), [], activities, [], runs, null, null, new DateOnly(2026, 12, 17));

		// Assert
		var adherence = result.Weeks.ShouldHaveSingleItem().Adherence.ShouldNotBeNull();
		(adherence.LongRuns, adherence.CompliantLongRuns, adherence.QualityRuns, adherence.SlotsMet, adherence.SlotsTotal).ShouldBe((1, 0, 0, 1, 3));
	}

	[Fact]
	public void AdherenceShouldIgnoreBaseRecoveryRunsAndRestDays()
	{
		// Arrange: a base run and nothing else in the week.
		var runs = new[] { TypedRun(1, new DateOnly(2026, 12, 8), "baseRecovery") };

		// Act
		var result = WeeklyRollups.Calculate(new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 13), [], [], [], runs, null, null, new DateOnly(2026, 12, 17));

		// Assert: base runs feed no slot and every default slot misses.
		var adherence = result.Weeks.ShouldHaveSingleItem().Adherence.ShouldNotBeNull();
		(adherence.QualityRuns, adherence.LongRuns, adherence.StrengthSessions, adherence.SlotsMet, adherence.SlotsTotal).ShouldBe((0, 0, 0, 0, 3));
	}

	[Fact]
	public void AdherenceShouldJudgeACustomTemplateAndSwitchOffZeroSlots()
	{
		// Arrange: intervals count as quality; 2 strength sessions meet a 2 minimum; a 0 long target has no slot.
		var runs = new[] { TypedRun(1, new DateOnly(2026, 12, 9), "intervals") };
		var activities = new[] { Strength(new DateOnly(2026, 12, 7)), Strength(new DateOnly(2026, 12, 9)) };
		var targets = new TargetSettings { PlannedQualityRunsPerWeek = 2, PlannedLongRunsPerWeek = 0, PlannedStrengthSessionsMin = 2, PlannedStrengthSessionsPerWeek = 3 };

		// Act
		var result = WeeklyRollups.Calculate(new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 13), [], activities, [], runs, null, targets, new DateOnly(2026, 12, 17));

		// Assert: the long slot is off, quality (1 of 2) misses, strength (2 of 2) meets.
		var adherence = result.Weeks.ShouldHaveSingleItem().Adherence.ShouldNotBeNull();
		(adherence.QualityRuns, adherence.PlannedQualityRuns, adherence.PlannedLongRuns, adherence.PlannedStrengthMin, adherence.SlotsMet, adherence.SlotsTotal).ShouldBe((1, 2, 0, 2, 1, 2));
	}

	[Fact]
	public void AdherenceShouldLeaveClippedAndCurrentWeeksUnscored()
	{
		// Arrange: a range from Wednesday to the Sunday of the week after next; only the middle full week is complete and past.
		var runs = new[] { TypedRun(1, new DateOnly(2026, 12, 9), "threshold") };

		// Act
		var result = WeeklyRollups.Calculate(new DateOnly(2026, 12, 9), new DateOnly(2026, 12, 27), [], [], [], runs, null, null, new DateOnly(2026, 12, 21));

		// Assert: the clipped first week and the current week (today inside it) show no adherence, the full past week does.
		var weeks = result.Weeks;
		weeks.Count.ShouldBe(3);
		weeks[0].Adherence.ShouldBeNull();
		weeks[1].Adherence.ShouldNotBeNull();
		weeks[2].Adherence.ShouldBeNull();
	}

	[Fact]
	public void AdherenceShouldSwitchTheStrengthSlotOffWhenTheMinimumIsZero()
	{
		// Arrange: a 0 minimum never counts as met — the slot is off, not free.
		var targets = new TargetSettings { PlannedStrengthSessionsMin = 0 };

		// Act
		var result = WeeklyRollups.Calculate(new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 13), [], [], [], [], null, targets, new DateOnly(2026, 12, 17));

		// Assert
		var adherence = result.Weeks.ShouldHaveSingleItem().Adherence.ShouldNotBeNull();
		(adherence.StrengthSessions, adherence.PlannedStrengthMin, adherence.SlotsMet, adherence.SlotsTotal).ShouldBe((0, 0, 0, 2));
	}

	[Fact]
	public void AdherenceShouldLeaveAWeekEndingOnTodayUnscored()
	{
		// Arrange: today is Sunday 2026-12-13; the week of Dec 7–13 ends on it, not before it.
		// Act
		var result = WeeklyRollups.Calculate(new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 13), [], [], [], [], null, null, new DateOnly(2026, 12, 13));

		// Assert
		result.Weeks.ShouldHaveSingleItem().Adherence.ShouldBeNull();
	}

	private static ActivityFacts Strength(DateOnly date) => new() { Date = date, TypeKey = "strength_training" };

	private static RunFacts TypedRun(long id, DateOnly date, string workoutType) =>
		new()
		{
			ActivityId = id,
			StartTimeLocal = date.ToDateTime(new TimeOnly(7, 30)),
			Date = date,
			TypeKey = "running",
			WorkoutType = workoutType,
			HrSource = "strap",
			DistanceM = 10000,
			AvgSpeedMps = 3.0m,
		};

	private static ActivityFacts Run(DateOnly date, decimal distanceM, decimal? durationS, decimal? movingS, decimal? load) =>
		new() { Date = date, TypeKey = "running", WorkoutType = "other", DistanceM = distanceM, DurationS = durationS, MovingS = movingS, TrainingLoad = load };

	private static RunFacts LongZ2(long id, DateOnly date, decimal distanceM, decimal avgSpeedMps, int avgHrBpm, int? z4S = null) =>
		new()
		{
			ActivityId = id,
			StartTimeLocal = date.ToDateTime(new TimeOnly(7, 30)),
			Date = date,
			TypeKey = "running",
			WorkoutType = "longZ2",
			HrSource = "strap",
			DistanceM = distanceM,
			AvgSpeedMps = avgSpeedMps,
			AvgHrBpm = avgHrBpm,
			Z4S = z4S,
		};

	private static BodyReading Reading(DateOnly date, int hour, int seq, WeeklyBodyDto values) =>
		new(date, date.ToDateTime(new TimeOnly(hour, 0)), seq, values);
}
