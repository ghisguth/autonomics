using Autonomics.Analytics.Activities;
using Autonomics.Analytics.Strength;
using Autonomics.Models;

using Shouldly;

using Xunit;

namespace Autonomics.Analytics.Tests;

public sealed class StrengthProgressionTests
{
	private const string Squat = "Dumbbell Bulgarian Split Squat";

	private static readonly DateOnly Start = new(2026, 11, 1);
	private static readonly DateOnly End = new(2026, 11, 30);

	[Fact]
	public void CalculateShouldFlagAUnitSlipAndLeaveItOutOfTheDelta()
	{
		// Arrange
		var sessions = Weighted(Squat, 27m, 30m, 77m, 30m, 32m);

		// Act
		var exercise = Single(Calculate(sessions));

		// Assert
		exercise.Cells.Select(c => c.Outlier).ShouldBe([false, false, true, false, false]);
		exercise.Cells[2].MaxWeightKg.ShouldBe(77m);
		exercise.FirstThirdKg.ShouldBe(27m);
		exercise.LastThirdKg.ShouldBe(32m);
		exercise.DeltaKg.ShouldBe(5m);
	}

	[Fact]
	public void CalculateShouldNotFlagAStepProgressionWhoseMadIsZero()
	{
		// Arrange: MAD = 0 (four of five equal), the last one is +10 kg, 12.5% of the median.
		var sessions = Weighted("Leg Press", 80m, 80m, 80m, 80m, 90m);

		// Act
		var exercise = Single(Calculate(sessions));

		// Assert
		exercise.Cells.ShouldAllBe(c => !c.Outlier);
	}

	[Theory]
	[InlineData(0.45)]
	[InlineData(2.2)]
	[InlineData(0.5)]
	[InlineData(2.0)]
	public void CalculateShouldFlagTheCommonUnitSlipFactors(double factor)
	{
		// Arrange
		var slipped = Math.Round(40m * (decimal)factor, 1);
		var sessions = Weighted("Curls", 40m, 40m, slipped, 40m);

		// Act
		var exercise = Single(Calculate(sessions));

		// Assert
		exercise.Cells.Select(c => c.Outlier).ShouldBe([false, false, true, false]);
	}

	[Fact]
	public void CalculateShouldUseTheThreeMadRuleWhenItIsWiderThanTheFloor()
	{
		// Arrange: median 50, MAD 20, so the bound is max(60, 17.5) = 60. 115 is 65 away, 105 is 55 away.
		var flagged = Weighted("Row", 30m, 50m, 70m, 50m, 115m);
		var kept = Weighted("Row", 30m, 50m, 70m, 50m, 105m);

		// Act
		var a = Single(Calculate(flagged));
		var b = Single(Calculate(kept));

		// Assert
		a.Cells.Select(c => c.Outlier).ShouldBe([false, false, false, false, true]);
		b.Cells.ShouldAllBe(c => !c.Outlier);
	}

	[Fact]
	public void CalculateShouldNeverFlagFewerThanThreeWeightedSessions()
	{
		// Arrange
		var sessions = Weighted("Curls", 10m, 100m);

		// Act
		var exercise = Single(Calculate(sessions));

		// Assert
		exercise.Cells.ShouldAllBe(c => !c.Outlier);
		exercise.DeltaKg.ShouldBe(90m);
	}

	[Theory]
	[InlineData(new[] { 10 }, null, null, null)]
	[InlineData(new[] { 10, 14 }, 10.0, 14.0, 4.0)]
	[InlineData(new[] { 10, 11, 12, 13, 15 }, 10.0, 15.0, 5.0)]
	[InlineData(new[] { 10, 11, 12, 13, 14, 16 }, 10.5, 15.0, 4.5)]
	[InlineData(new[] { 10, 11, 12, 13, 14, 15, 16, 17, 20 }, 11.0, 17.0, 6.0)]
	public void CalculateShouldCompareTheMediansOfTheFirstAndLastThird(int[] weights, double? first, double? last, double? delta)
	{
		// Arrange
		var sessions = Weighted("Press", [.. weights.Select(w => (decimal)w)]);

		// Act
		var exercise = Single(Calculate(sessions));

		// Assert
		exercise.FirstThirdKg.ShouldBe((decimal?)first);
		exercise.LastThirdKg.ShouldBe((decimal?)last);
		exercise.DeltaKg.ShouldBe((decimal?)delta);
	}

	[Fact]
	public void CalculateShouldTakeTheMeanOfTheMiddleTwoForAnEvenCountAndRoundTheDeltaFromTheUnroundedDifference()
	{
		// Arrange: one session per window; 38.5 - 37.25 = 1.25 -> 1.3, and the first third rounds 37.25 -> 37.3.
		var sessions = Weighted("Weighted Leg Curl", 37.25m, 38.5m);

		// Act
		var exercise = Single(Calculate(sessions));

		// Assert
		exercise.FirstThirdKg.ShouldBe(37.3m);
		exercise.LastThirdKg.ShouldBe(38.5m);
		exercise.DeltaKg.ShouldBe(1.3m);
	}

	[Fact]
	public void CalculateShouldFollowSessionOrderForAFallingLift()
	{
		// Arrange
		var sessions = Weighted("Press", 40m, 38m, 36m, 34m, 32m, 30m);

		// Act
		var exercise = Single(Calculate(sessions));

		// Assert
		(exercise.FirstThirdKg, exercise.LastThirdKg, exercise.DeltaKg).ShouldBe((39m, 31m, -8m));
	}

	[Theory]
	[InlineData(135.0, false)]
	[InlineData(135.1, true)]
	public void CalculateShouldFlagOnlyBeyondTheBound(double last, bool expected)
	{
		// Arrange: MAD 0, median 100, so the bound is the 35 kg floor.
		var sessions = Weighted("Row", 100m, 100m, 100m, 100m, (decimal)last);

		// Act
		var exercise = Single(Calculate(sessions));

		// Assert
		exercise.Cells[4].Outlier.ShouldBe(expected);
	}

	[Fact]
	public void CalculateShouldNotFlagASustainedStepUpAfterAPlateau()
	{
		// Arrange: median 20, MAD 0, bound 7, so today the four 30s are outliers; they recur, so they are progress.
		var sessions = Weighted("Row", 20m, 20m, 20m, 20m, 20m, 20m, 30m, 30m, 30m, 30m);

		// Act
		var exercise = Single(Calculate(sessions));

		// Assert
		exercise.Cells.ShouldAllBe(c => !c.Outlier);
		(exercise.FirstThirdKg, exercise.LastThirdKg, exercise.DeltaKg).ShouldBe((20m, 30m, 10m));
	}

	[Fact]
	public void CalculateShouldNotFlagANearEqualClusterAfterAPlateau()
	{
		// Arrange: median 20, MAD 0, bound 7; the new level recurs in a tight cluster within 10 % of itself.
		var sessions = Weighted("Row", 20m, 20m, 20m, 20m, 20m, 20m, 30m, 31m, 32m, 30.5m);

		// Act
		var exercise = Single(Calculate(sessions));

		// Assert
		exercise.Cells.ShouldAllBe(c => !c.Outlier);
		exercise.DeltaKg.ShouldBe(11m);
	}

	[Theory]
	[InlineData(33.0, false)]
	[InlineData(33.4, true)]
	public void CalculateShouldApplyTheTenPercentRecurrenceBoundary(double pair, bool expected)
	{
		// Arrange: median 20, bound 7; |30 - 33| = 3 <= 3.3 recurs, |30 - 33.4| = 3.4 > 3.34 does not.
		var sessions = Weighted("Row", 20m, 20m, 20m, 20m, 20m, 20m, 30m, (decimal)pair);

		// Act
		var exercise = Single(Calculate(sessions));

		// Assert
		exercise.Cells[6].Outlier.ShouldBe(expected);
		exercise.Cells[7].Outlier.ShouldBe(expected);
	}

	// passes-at-base: the <= recurrence shipped with M6.7; this pins the exact-equality boundary against a bare < (M6.37).
	[Fact]
	public void CalculateShouldApplyTheRecurrenceAtExactEquality()
	{
		// Arrange: median 20, bound 7; |28.8 - 32| = 3.2 equals 0.1 * 32 = 3.2 exactly, so the pair recurs and both lose the flag.
		var sessions = Weighted("Row", 20m, 20m, 20m, 20m, 20m, 20m, 28.8m, 32m);

		// Act
		var exercise = Single(Calculate(sessions));

		// Assert
		exercise.Cells.ShouldAllBe(c => !c.Outlier);
	}

	// passes-at-base: the old rule already flags two unrelated single slips; this locks that the new rule keeps them flagged (Done-when #2).
	[Fact]
	public void CalculateShouldKeepTwoUnrelatedSlipsFlagged()
	{
		// Arrange: 66 is 2.2x and 13.5 is 0.45x the median 30; neither is within 10 % of the other, and both sit beyond the caps.
		var sessions = Weighted("Row", 30m, 30m, 30m, 30m, 30m, 66m, 13.5m);

		// Act
		var exercise = Single(Calculate(sessions));

		// Assert
		exercise.Cells.Select(c => c.Outlier).ShouldBe([false, false, false, false, false, true, true]);
	}

	// passes-at-base: the old rule already flags a x2 jump above the 35 % floor; this locks that the new cap keeps the doubling flagged (Done-when #2, option B).
	[Fact]
	public void CalculateShouldKeepFlaggingADumbbellDoublingThatRecurs()
	{
		// Arrange: median 16, bound 5.6; 34 and 36 are at least 1.8 * 16 = 28.8, so the cap keeps them flagged even though they recur.
		var sessions = Weighted("Flye", 16m, 16m, 16m, 16m, 16m, 16m, 16m, 16m, 34m, 34m, 36m, 34m);

		// Act
		var exercise = Single(Calculate(sessions));

		// Assert
		exercise.Cells.Select(c => c.Outlier).ShouldBe([false, false, false, false, false, false, false, false, true, true, true, true]);
		exercise.DeltaKg.ShouldBe(0m);
	}

	[Fact]
	public void CalculateShouldFlagARecurringDropToHalfTheMedian()
	{
		// Arrange: 10 is at most 0.55 * 20 = 11 and stays flagged; 12 is above the cap, and the two 12s recur, so they lose the flag.
		var dropped = Weighted("Row", 20m, 20m, 20m, 20m, 20m, 20m, 10m, 10m);
		var nearDrop = Weighted("Row", 20m, 20m, 20m, 20m, 20m, 20m, 12m, 12m);

		// Act
		var a = Single(Calculate(dropped));
		var b = Single(Calculate(nearDrop));

		// Assert
		a.Cells.Select(c => c.Outlier).ShouldBe([false, false, false, false, false, false, true, true]);
		b.Cells.Select(c => c.Outlier).ShouldBe([false, false, false, false, false, false, false, false]);
	}

	// passes-at-base: the old rule already flags both; this locks that a capped candidate cannot un-flag an uncapped neighbour (Amendment order).
	[Fact]
	public void CalculateShouldSkipACappedCandidateInTheInnerScanBeforeItCanUnflagANeighbour()
	{
		// Arrange: median 20, bound 7; 37 is at least 1.8 * 20 = 36 and stays flagged, and 35 has no uncapped candidate within 10 % of it.
		var sessions = Weighted("Row", 20m, 20m, 20m, 20m, 20m, 20m, 35m, 37m);

		// Act
		var exercise = Single(Calculate(sessions));

		// Assert
		exercise.Cells.Select(c => c.Outlier).ShouldBe([false, false, false, false, false, false, true, true]);
	}

	// passes-at-base: the outer IsCapped guard shipped with M6.7, so the [37, 34] order passes at Base; removing the guard turns it red.
	[Fact]
	public void CalculateShouldSkipACappedCandidateInTheOuterScanBeforeItCanPair()
	{
		// Arrange: median 20, bound 7; 37 is at least 1.8 * 20 = 36 (capped) and 34 is within 10 % of it (|37 - 34| = 3 <= 3.7). The outer scan must skip capped 37 before it can pair with 34; both stay flagged.
		var sessions = Weighted("Row", 20m, 20m, 20m, 20m, 20m, 20m, 37m, 34m);

		// Act
		var exercise = Single(Calculate(sessions));

		// Assert
		exercise.Cells.Select(c => c.Outlier).ShouldBe([false, false, false, false, false, false, true, true]);
	}

	[Fact]
	public void CalculateShouldTakeTheMedianOfAWindowOfEvenSize()
	{
		// Arrange: 6 cells, windows of 2: median(10, 11) = 10.5, median(15, 16) = 15.5.
		var sessions = Weighted("Press", 10m, 11m, 12m, 13m, 15m, 16m);

		// Act
		var exercise = Single(Calculate(sessions));

		// Assert
		exercise.FirstThirdKg.ShouldBe(10.5m);
		exercise.LastThirdKg.ShouldBe(15.5m);
	}

	[Fact]
	public void CalculateShouldKeepADuplicateExerciseOfOneSessionAsItsMaxWeightAndSummedVolume()
	{
		// Arrange
		var session = Session(1, 1, "Full Body A", Entry("Squat", 20m, 400m), Entry("Squat", 25m, 500m));

		// Act
		var exercise = Single(Calculate(session));

		// Assert
		exercise.Cells.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
			c => c.Performed.ShouldBeTrue(),
			c => c.MaxWeightKg.ShouldBe(25m),
			c => c.VolumeKg.ShouldBe(900m));
	}

	[Fact]
	public void CalculateShouldKeepTwoSessionsOfOneDaySeparate()
	{
		// Arrange
		var morning = Session(2, 1, "Full Body A", Entry("Squat", 20m, 100m));
		var evening = Session(1, 1, "Full Body A", Entry("Squat", 30m, 200m));
		evening = Rebase(evening, hour: 18);

		// Act
		var routine = Calculate(evening, morning).Routines.ShouldHaveSingleItem();

		// Assert
		routine.Sessions.Select(s => s.ActivityId).ShouldBe([2, 1]);
		var cells = routine.Exercises.ShouldHaveSingleItem().Cells;
		cells.Select(c => (c.ActivityId, c.MaxWeightKg)).ShouldBe([(2, 20m), (1, 30m)]);
	}

	[Theory]
	[InlineData("UNKNOWN")]
	[InlineData("CARDIO")]
	[InlineData("REST")]
	[InlineData("cardio")]
	public void CalculateShouldExcludeNoiseCategoriesFromTheMatrixButCountThemInTheSession(string category)
	{
		// Arrange
		var session = Session(1, 1, "Full Body A", Entry("Squat", 20m, 400m, sets: 3, reps: 30), Entry("Whatever", 0m, 50m, sets: 2, reps: 20, category: category));

		// Act
		var routine = Calculate(session).Routines.ShouldHaveSingleItem();

		// Assert
		routine.Exercises.Select(e => e.Exercise).ShouldBe(["Squat"]);
		var dto = routine.Sessions.ShouldHaveSingleItem();
		(dto.Sets, dto.Reps, dto.TonnageKg).ShouldBe((5, 50, 450m));
	}

	[Fact]
	public void CalculateShouldExcludeTheExerciseNamedUnknownAndAnExerciseWithoutACategoryIsKept()
	{
		// Arrange
		var session = Session(1, 1, "Full Body A", Entry("Unknown", 20m, 100m, category: "CURL"), Entry("Curl", 20m, 100m, category: null));

		// Act
		var routine = Calculate(session).Routines.ShouldHaveSingleItem();

		// Assert
		routine.Exercises.Select(e => e.Exercise).ShouldBe(["Curl"]);
	}

	[Fact]
	public void CalculateShouldKeepBodyweightDistinctFromAbsent()
	{
		// Arrange
		var first = Session(1, 1, "Full Body A", Entry("Pull Up", null, null), Entry("Squat", 20m, 100m));
		var second = Session(2, 2, "Full Body A", Entry("Squat", 22m, 100m));

		// Act
		var routine = Calculate(first, second).Routines.ShouldHaveSingleItem();

		// Assert
		var pullUp = routine.Exercises.Single(e => e.Exercise == "Pull Up");
		pullUp.Cells.Select(c => (c.Performed, c.MaxWeightKg, c.VolumeKg, c.Outlier)).ShouldBe([(true, null, null, false), (false, null, null, false)]);
		(pullUp.FirstThirdKg, pullUp.LastThirdKg, pullUp.DeltaKg).ShouldBe((null, null, null));
	}

	[Fact]
	public void CalculateShouldTakeTheWeightedMaxWhenASessionHoldsTheExerciseWeightedAndBodyweight()
	{
		// Arrange
		var session = Session(1, 1, "Full Body A", Entry("Dip", null, null), Entry("Dip", 10m, 100m));

		// Act
		var cell = Single(Calculate(session)).Cells.ShouldHaveSingleItem();

		// Assert
		(cell.Performed, cell.MaxWeightKg, cell.VolumeKg).ShouldBe((true, 10m, 100m));
	}

	[Fact]
	public void CalculateShouldGroupByTrimmedNameWithStrengthAsTheDefaultAndSortOrdinally()
	{
		// Arrange
		var sessions = new[]
		{
			Session(1, 1, " Full Body B ", Entry("Squat", 20m, 100m)),
			Session(2, 2, "Full Body A", Entry("Squat", 20m, 100m)),
			Session(3, 3, null, Entry("Squat", 20m, 100m)),
			Session(4, 4, "  ", Entry("Squat", 20m, 100m)),
			Session(5, 5, "Full Body B", Entry("Squat", 20m, 100m)),
		};

		// Act
		var response = Calculate(sessions);

		// Assert
		response.Routines.Select(r => (r.Routine, r.Sessions.Count)).ShouldBe([("Full Body A", 1), ("Full Body B", 2), ("Strength", 2)]);
	}

	[Fact]
	public void CalculateShouldSumTheSessionsTheCadenceAndTheTonnageUnrounded()
	{
		// Arrange: 3 sessions over 8 days in a 30-day range; tonnages 100.04 + 100.04 + 100.04 = 300.12 -> 300.1, each shows 100.0.
		var sessions = new[]
		{
			Session(1, 1, "A", Entry("Squat", 20m, 100.04m)),
			Session(2, 4, "A", Entry("Squat", 20m, 100.04m)),
			Session(3, 8, "B", Entry("Squat", 20m, 100.04m)),
		};

		// Act
		var response = Calculate(sessions);

		// Assert
		(response.Sessions, response.SpanDays, response.SessionsPerWeek, response.TotalTonnageKg).ShouldBe((3, 8, 0.7m, 300.1m));
		response.Routines[0].Sessions[0].TonnageKg.ShouldBe(100m);
	}

	[Fact]
	public void CalculateShouldDivideTheCadenceByTheRequestedRangeNotTheSessionSpan()
	{
		// Arrange: one session in a 90-day range is 1 / (90 / 7) = 0.078 per week, never 7.0.
		var session = Session(1, 1, "A", Entry("Squat", 20m, 100m));

		// Act
		var response = StrengthProgression.Calculate(Start, Start.AddDays(89), [session]);

		// Assert
		(response.Sessions, response.SpanDays, response.SessionsPerWeek).ShouldBe((1, 1, 0.1m));
	}

	[Fact]
	public void CalculateShouldSumCellSetsAndRepsOverADuplicateExerciseAndKeepNullsWithoutCounts()
	{
		// Arrange
		var counted = Session(1, 1, "A", Entry("Squat", 20m, 200m, sets: 3, reps: 30), Entry("Squat", 25m, 100m, sets: 2, reps: 16));
		var uncounted = Session(2, 2, "A", Entry("Squat", 20m, 200m));

		// Act
		var cells = Single(Calculate(counted, uncounted)).Cells;

		// Assert
		(cells[0].Sets, cells[0].Reps).ShouldBe((5, 46));
		(cells[1].Sets, cells[1].Reps).ShouldBe((null, null));
	}

	[Fact]
	public void CalculateShouldAnswerSetsAndWorkMinutesPerWeekSkippingSessionsWithoutAValue()
	{
		// Arrange: 30 days is 30 / 7 weeks; 30 sets give 7.0 a week, 3000 s (50 min) of moving time 11.7 a week.
		var timed = Rebase(Session(1, 1, "A", Entry("Squat", 20m, 100m, sets: 12)), movingS: 3000m);
		var untimed = Rebase(Session(2, 2, "A", Entry("Squat", 20m, 100m, sets: 18)), durationS: 1200m);

		// Act
		var response = Calculate(timed, untimed);

		// Assert
		(response.SetsPerWeek, response.WorkMinutesPerWeek).ShouldBe((7.0m, 11.7m));
	}

	[Fact]
	public void CalculateShouldAnswerNullSetsAndWorkMinutesPerWeekWhenNoSessionHasThem()
	{
		// Arrange
		var session = Session(1, 1, "A", Entry("Squat", 20m, 100m));

		// Act
		var (empty, bare) = (Calculate(), Calculate(session));

		// Assert
		(empty.SetsPerWeek, empty.WorkMinutesPerWeek, bare.SetsPerWeek, bare.WorkMinutesPerWeek).ShouldBe((null, null, null, null));
	}

	[Fact]
	public void CalculateShouldAnswerNullWorkMinutesPerWeekWhenEveryMovingTimeIsZero()
	{
		// Arrange
		var first = Rebase(Session(1, 1, "A", Entry("Squat", 20m, 100m)), movingS: 0m);
		var second = Rebase(Session(2, 2, "A", Entry("Squat", 20m, 100m)), movingS: 0m);

		// Act
		var response = Calculate(first, second);

		// Assert
		response.WorkMinutesPerWeek.ShouldBeNull();
	}

	// passes-at-base: the M6.8 Done-when mandates this guard; Base sums [3000, 0] to 3000 s, so it passes there by construction.
	[Fact]
	public void CalculateShouldStillAnswerWorkMinutesPerWeekWhenOneMovingTimeIsZero()
	{
		// Arrange: 30 days is 30 / 7 weeks; 3000 s (50 min) of moving time is 11.7 a week; the 0 adds nothing.
		var timed = Rebase(Session(1, 1, "A", Entry("Squat", 20m, 100m)), movingS: 3000m);
		var zero = Rebase(Session(2, 2, "A", Entry("Squat", 20m, 100m)), movingS: 0m);

		// Act
		var response = Calculate(timed, zero);

		// Assert
		response.WorkMinutesPerWeek.ShouldBe(11.7m);
	}

	[Fact]
	public void CalculateShouldAnswerNullsForARangeWithoutSessions()
	{
		// Arrange / Act
		var response = Calculate();

		// Assert
		(response.Sessions, response.SpanDays, response.SessionsPerWeek, response.TotalTonnageKg).ShouldBe((0, 0, null, null));
		response.Routines.ShouldBeEmpty();
		(response.From, response.To).ShouldBe((Start, End));
	}

	[Fact]
	public void CalculateShouldLeaveTonnageAndSetsNullWithoutValues()
	{
		// Arrange
		var session = Session(1, 1, "A", Entry("Pull Up", null, null));

		// Act
		var response = Calculate(session);

		// Assert
		response.TotalTonnageKg.ShouldBeNull();
		var dto = response.Routines.ShouldHaveSingleItem().Sessions.ShouldHaveSingleItem();
		(dto.Sets, dto.Reps, dto.TonnageKg).ShouldBe((null, null, null));
	}

	[Fact]
	public void CalculateShouldIgnoreOtherKindsAndSessionsOutsideTheRange()
	{
		// Arrange
		var run = Session(1, 1, "Run", Entry("Squat", 20m, 100m));
		var sessions = new[]
		{
			Rebase(run, typeKey: "running", workoutType: "threshold"),
			Rebase(Session(2, 1, "Walk", Entry("Squat", 20m, 100m)), typeKey: "walking"),
			Session(3, -1, "Before", Entry("Squat", 20m, 100m)),
			Session(4, 31, "After", Entry("Squat", 20m, 100m)),
			Session(5, 2, "In", Entry("Squat", 20m, 100m)),
		};

		// Act
		var response = Calculate(sessions);

		// Assert
		response.Sessions.ShouldBe(1);
		response.Routines.Select(r => r.Routine).ShouldBe(["In"]);
	}

	[Fact]
	public void CalculateShouldRoundSessionValuesAndNeverExposeTheName()
	{
		// Arrange
		var session = Rebase(Session(1, 1, "Full Body A", Entry("Squat", 20m, 100m)), durationS: 3600.5m, movingS: 3000.4m, anaerobicTe: 2.25m, trainingLoad: 80.04m, avgHr: 110, maxHr: 150);

		// Act
		var dto = Calculate(session).Routines.ShouldHaveSingleItem().Sessions.ShouldHaveSingleItem();

		// Assert
		(dto.DurationS, dto.MovingS, dto.AnaerobicTe, dto.TrainingLoad, dto.AvgHrBpm, dto.MaxHrBpm).ShouldBe((3601m, 3000m, 2.3m, 80m, 110, 150));
	}

	[Fact]
	public void CalculateShouldReportPlannedVsDoneAndComplianceOverTheRange()
	{
		// Arrange: 3 sessions in a 35-day range against 3 per week: 3 of 15.0 planned is 20.0%.
		var sessions = new[] { Session(1, 1, "A", Entry("Squat", 20m, 100m)), Session(2, 2, "A", Entry("Squat", 20m, 100m)), Session(3, 3, "A", Entry("Squat", 20m, 100m)) };

		// Act
		var response = StrengthProgression.Calculate(Start, Start.AddDays(34), sessions);

		// Assert
		(response.PlannedSessionsPerWeek, response.PlannedSessions, response.CompliancePercent).ShouldBe((3, 15.0m, 20.0m));
	}

	[Fact]
	public void CalculateShouldShowTheZeroSessionGapAsZeroPercentNotMissing()
	{
		// Act
		var response = StrengthProgression.Calculate(Start, Start.AddDays(34), []);

		// Assert
		(response.Sessions, response.PlannedSessionsPerWeek, response.PlannedSessions, response.CompliancePercent).ShouldBe((0, 3, 15.0m, 0m));
	}

	[Fact]
	public void CalculateShouldJudgeAgainstACustomPlannedCount()
	{
		// Arrange: 3 sessions in a 35-day range against 2 per week: 3 of 10.0 planned is 30.0%.
		var sessions = new[] { Session(1, 1, "A", Entry("Squat", 20m, 100m)), Session(2, 2, "A", Entry("Squat", 20m, 100m)), Session(3, 3, "A", Entry("Squat", 20m, 100m)) };
		var targets = new TargetSettings { PlannedStrengthSessionsPerWeek = 2 };

		// Act
		var response = StrengthProgression.Calculate(Start, Start.AddDays(34), sessions, targets);

		// Assert
		(response.PlannedSessionsPerWeek, response.PlannedSessions, response.CompliancePercent).ShouldBe((2, 10.0m, 30.0m));
	}

	[Fact]
	public void CalculateShouldLeaveComplianceNullWhenNoSessionsArePlanned()
	{
		// Arrange
		var sessions = new[] { Session(1, 1, "A", Entry("Squat", 20m, 100m)) };
		var targets = new TargetSettings { PlannedStrengthSessionsPerWeek = 0 };

		// Act
		var response = StrengthProgression.Calculate(Start, Start.AddDays(34), sessions, targets);

		// Assert
		(response.PlannedSessionsPerWeek, response.PlannedSessions, response.CompliancePercent).ShouldBe((0, 0m, null));
	}

	[Fact]
	public void CalculateShouldExcludeWarmupSetsAndSuggestOneIncrementOnAddLoad()
	{
		// Arrange: 60 kg is under 80% of the 100 kg top, so it is a warm-up; the two 100 kg sets are working.
		var sessions = new[] { Session(1, 1, "Full Body A", Entry("Squat", 100m, 300m)) };
		var fit = Fit((1, [Set("Squat", 10, 60m), Set("Squat", 12, 100m), Set("Squat", 12, 100m)]));

		// Act
		var advice = Single(StrengthProgression.Calculate(Start, End, sessions, null, Settings("Squat", 8, 12, 2.5m), fit)).Advice;

		// Assert
		advice.ShouldNotBeNull();
		advice.Verdict.ShouldBe(StrengthAdviceVerdict.AddLoad);
		advice.MinReps.ShouldBe(8);
		advice.MaxReps.ShouldBe(12);
		advice.IncrementKg.ShouldBe(2.5m);
		advice.SuggestedWeightKg.ShouldBe(102.5m);
		advice.SessionActivityId.ShouldBe(1);
		advice.SessionDate.ShouldBe(Start);
		advice.WorkingSets.Select(s => (s.Reps, s.WeightKg)).ShouldBe([(12, 100m), (12, 100m)]);
		advice.WarmupSetsIgnored.ShouldBe(1);
	}

	[Fact]
	public void CalculateShouldSayHoldWhenTheRepsLandMidRange()
	{
		// Arrange
		var sessions = new[] { Session(1, 1, "Full Body A", Entry("Squat", 100m, 220m)) };
		var fit = Fit((1, [Set("Squat", 10, 100m), Set("Squat", 12, 100m)]));

		// Act
		var advice = Single(StrengthProgression.Calculate(Start, End, sessions, null, Settings("Squat", 8, 12, 2.5m), fit)).Advice;

		// Assert
		advice.ShouldNotBeNull();
		advice.Verdict.ShouldBe(StrengthAdviceVerdict.Hold);
		advice.SuggestedWeightKg.ShouldBeNull();
		advice.WorkingSets.Count.ShouldBe(2);
	}

	[Fact]
	public void CalculateShouldSayTooLightWhenEveryWorkingSetIsTwoRepsOverTheTopAndSuggestTwoIncrements()
	{
		// Arrange: 13 is one rep over the top but below 14, so the verdict stays addLoad; every set at 14+ is too light.
		var sessions = new[] { Session(1, 1, "Full Body A", Entry("Squat", 100m, 290m)) };
		var oneOver = Fit((1, [Set("Squat", 13, 100m), Set("Squat", 14, 100m)]));
		var tooLight = Fit((1, [Set("Squat", 14, 100m), Set("Squat", 15, 100m)]));

		// Act
		var addLoad = Single(StrengthProgression.Calculate(Start, End, sessions, null, Settings("Squat", 8, 12, 2.5m), oneOver)).Advice;
		var advice = Single(StrengthProgression.Calculate(Start, End, sessions, null, Settings("Squat", 8, 12, 2.5m), tooLight)).Advice;

		// Assert
		addLoad.ShouldNotBeNull();
		addLoad.Verdict.ShouldBe(StrengthAdviceVerdict.AddLoad);
		advice.ShouldNotBeNull();
		advice.Verdict.ShouldBe(StrengthAdviceVerdict.TooLight);
		advice.SuggestedWeightKg.ShouldBe(105m);
	}

	[Fact]
	public void CalculateShouldCountEveryBodyweightSetAsWorkingAndSuggestNoWeight()
	{
		// Arrange: no positive weight in the session, so nothing is a warm-up and no increment can be suggested.
		var sessions = new[] { Session(1, 1, "Full Body A", Entry("Pull Up", null, null)) };
		var fit = Fit((1, [Set("Pull Up", 12, null), Set("Pull Up", 12, null)]));

		// Act
		var advice = Single(StrengthProgression.Calculate(Start, End, sessions, null, Settings("Pull Up", 8, 12, 2.5m), fit)).Advice;

		// Assert
		advice.ShouldNotBeNull();
		advice.Verdict.ShouldBe(StrengthAdviceVerdict.AddLoad);
		advice.SuggestedWeightKg.ShouldBeNull();
		advice.WorkingSets.Select(s => (s.Reps, s.WeightKg)).ShouldBe([(12, null), (12, null)]);
		advice.WarmupSetsIgnored.ShouldBe(0);
	}

	// passes-at-base: advice stays null for an unconfigured exercise, without FIT sets or without settings
	[Fact]
	public void CalculateShouldLeaveAdviceNullWhenTheExerciseIsUnconfiguredOrHasNoFitSets()
	{
		// Arrange
		var sessions = new[] { Session(1, 1, "Full Body A", Entry("Squat", 100m, 120m)) };
		var fit = Fit((1, [Set("Squat", 12, 100m)]));

		// Act
		var unconfigured = Single(StrengthProgression.Calculate(Start, End, sessions, null, Settings("Bench Press", 8, 12), fit)).Advice;
		var noFit = Single(StrengthProgression.Calculate(Start, End, sessions, null, Settings("Squat", 8, 12), null)).Advice;
		var noSettings = Single(StrengthProgression.Calculate(Start, End, sessions, null, null, fit)).Advice;

		// Assert
		unconfigured.ShouldBeNull();
		noFit.ShouldBeNull();
		noSettings.ShouldBeNull();
	}

	// passes-at-base: a configured exercise whose sets carry no reps still gets no advice
	[Fact]
	public void CalculateShouldLeaveAdviceNullWhenNoSetOfTheExerciseHasReps()
	{
		// Arrange
		var sessions = new[] { Session(1, 1, "Full Body A", Entry("Squat", 100m, 0m)) };
		var fit = Fit((1, [Set("Squat", null, 100m), Set("Squat", 0, 100m)]));

		// Act
		var advice = Single(StrengthProgression.Calculate(Start, End, sessions, null, Settings("Squat", 8, 12), fit)).Advice;

		// Assert
		advice.ShouldBeNull();
	}

	[Fact]
	public void CalculateShouldReadTheLatestSessionThatCarriesTheExercise()
	{
		// Arrange: day 1 has the exercise at 8 reps (hold), day 2 at 12 (addLoad); the later session wins.
		var sessions = new[]
		{
			Session(1, 1, "Full Body A", Entry("Squat", 100m, 80m)),
			Session(2, 2, "Full Body A", Entry("Squat", 100m, 120m)),
		};
		var fit = Fit((1, [Set("Squat", 8, 100m)]), (2, [Set("Squat", 12, 100m)]));

		// Act
		var advice = Single(StrengthProgression.Calculate(Start, End, sessions, null, Settings("Squat", 8, 12, 2.5m), fit)).Advice;

		// Assert
		advice.ShouldNotBeNull();
		advice.SessionActivityId.ShouldBe(2);
		advice.SessionDate.ShouldBe(Start.AddDays(1));
		advice.Verdict.ShouldBe(StrengthAdviceVerdict.AddLoad);
	}

	[Fact]
	public void CalculateShouldIgnoreTheCardioAndNoiseSetsOfTheSession()
	{
		// Arrange: the cardio set carries no reps and the noise entry is not an exercise; neither may skew the verdict.
		var sessions = new[] { Session(1, 1, "Full Body A", Entry("Squat", 100m, 120m)) };
		var fit = Fit((1, [Set("Cardio", null, null, "Cardio"), Set("Unknown", 12, 100m, "Unknown"), Set("Squat", 12, 100m)]));

		// Act
		var advice = Single(StrengthProgression.Calculate(Start, End, sessions, null, Settings("Squat", 8, 12, 2.5m), fit)).Advice;

		// Assert
		advice.ShouldNotBeNull();
		advice.Verdict.ShouldBe(StrengthAdviceVerdict.AddLoad);
		advice.WorkingSets.Count.ShouldBe(1);
		advice.WarmupSetsIgnored.ShouldBe(0);
	}

	[Fact]
	public void CalculateShouldMatchTheConfiguredNameCaseInsensitively()
	{
		// Arrange
		var sessions = new[] { Session(1, 1, "Full Body A", Entry("Leg Press", 267m, 360m)) };
		var fit = Fit((1, [Set("Leg Press", 12, 267m)]));

		// Act
		var advice = Single(StrengthProgression.Calculate(Start, End, sessions, null, Settings("leg press", 8, 12, 2.5m), fit)).Advice;

		// Assert
		advice.ShouldNotBeNull();
		advice.Verdict.ShouldBe(StrengthAdviceVerdict.AddLoad);
	}

	private static FitSetFacts Set(string exercise, int? reps, decimal? weightKg, string? category = "SQUAT") => new(category, exercise, reps, weightKg, null);

	private static StrengthSettings Settings(string exercise, int minReps, int maxReps, decimal? incrementKg = null) =>
		new()
		{
			Exercises = [new StrengthExerciseSetting { Exercise = exercise, MinReps = minReps, MaxReps = maxReps, IncrementKg = incrementKg }],
		};

	private static Dictionary<long, IReadOnlyList<FitSetFacts>> Fit(params (long ActivityId, FitSetFacts[] Sets)[] entries) =>
		entries.ToDictionary(e => e.ActivityId, e => (IReadOnlyList<FitSetFacts>)e.Sets);

	private static StrengthResponse Calculate(params StrengthSessionFacts[] sessions) => StrengthProgression.Calculate(Start, End, sessions);

	private static StrengthExerciseDto Single(StrengthResponse response) => response.Routines.ShouldHaveSingleItem().Exercises.ShouldHaveSingleItem();

	private static StrengthSessionFacts[] Weighted(string exercise, params decimal[] weights) =>
		[.. weights.Select((w, i) => Session(i + 1, i + 1, "Full Body A", Entry(exercise, w, w * 10m)))];

	private static StrengthSetFacts Entry(string exercise, decimal? weight, decimal? volume, int? sets = null, int? reps = null, string? category = "SQUAT") =>
		new() { Exercise = exercise, MaxWeightKg = weight, VolumeKg = volume, Sets = sets, Reps = reps, Category = category };

	private static StrengthSessionFacts Session(long id, int day, string? name, params StrengthSetFacts[] sets) => new()
	{
		ActivityId = id,
		Date = Start.AddDays(day - 1),
		StartTimeLocal = Start.AddDays(day - 1).ToDateTime(new TimeOnly(7, 0)),
		TypeKey = "strength_training",
		Name = name,
		Sets = sets,
	};

	private static StrengthSessionFacts Rebase(
		StrengthSessionFacts s,
		int? hour = null,
		string? typeKey = null,
		string? workoutType = null,
		decimal? durationS = null,
		decimal? movingS = null,
		decimal? anaerobicTe = null,
		decimal? trainingLoad = null,
		int? avgHr = null,
		int? maxHr = null) => new()
		{
			ActivityId = s.ActivityId,
			Date = s.Date,
			StartTimeLocal = hour is { } h ? s.Date.ToDateTime(new TimeOnly(h, 0)) : s.StartTimeLocal,
			TypeKey = typeKey ?? s.TypeKey,
			WorkoutType = workoutType ?? s.WorkoutType,
			Name = s.Name,
			DurationS = durationS ?? s.DurationS,
			MovingS = movingS ?? s.MovingS,
			AnaerobicTe = anaerobicTe ?? s.AnaerobicTe,
			TrainingLoad = trainingLoad ?? s.TrainingLoad,
			AvgHrBpm = avgHr ?? s.AvgHrBpm,
			MaxHrBpm = maxHr ?? s.MaxHrBpm,
			Sets = s.Sets,
		};
}
