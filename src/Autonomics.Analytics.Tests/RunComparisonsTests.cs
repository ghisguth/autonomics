using Autonomics.Analytics.Runs;
using Autonomics.Models;

using Shouldly;

using Xunit;

namespace Autonomics.Analytics.Tests;

public sealed class RunComparisonsTests
{
	private static readonly DateOnly Start = new(2026, 11, 1);
	private static readonly DateOnly End = new(2026, 11, 30);

	[Theory]
	[InlineData("threshold", RunComparisonBasis.Peak)]
	[InlineData("intervals", RunComparisonBasis.Peak)]
	[InlineData("vo2max", RunComparisonBasis.Peak)]
	[InlineData("sprint", RunComparisonBasis.Peak)]
	[InlineData("longZ2", RunComparisonBasis.SteadyState)]
	[InlineData("baseRecovery", RunComparisonBasis.SteadyState)]
	[InlineData("trail", RunComparisonBasis.SteadyState)]
	[InlineData("other", RunComparisonBasis.SteadyState)]
	public void CalculateShouldJudgeHardTypesOnThePeakAndTheRestOnTheSteadyState(string workoutType, RunComparisonBasis expected)
	{
		// Arrange / Act
		var group = Calculate(Run(1, workoutType)).Groups.ShouldHaveSingleItem();

		// Assert
		group.Basis.ShouldBe(expected);
	}

	[Fact]
	public void CalculateShouldListGroupsInWorkoutTypeOrderAndSessionsByStartThenId()
	{
		// Arrange
		var runs = new[]
		{
			Run(3, "other"),
			Run(9, "threshold", day: 5),
			Run(8, "threshold", day: 5),
			Run(7, "threshold", day: 2),
			Run(5, "longZ2"),
		};

		// Act
		var response = Calculate(runs);

		// Assert
		response.TotalRuns.ShouldBe(5);
		response.Groups.Select(g => g.WorkoutType).ShouldBe([WorkoutType.Threshold, WorkoutType.LongZ2, WorkoutType.Other]);
		response.Groups[0].Sessions.Select(s => s.ActivityId).ShouldBe([7L, 8L, 9L]);
	}

	[Fact]
	public void CalculateShouldIgnoreRunsOutsideTheRangeAndActivitiesWithoutAWorkoutType()
	{
		// Arrange
		var runs = new[] { Run(1, "trail"), Run(2, "trail", day: 30), Run(3, "trail", day: 31), Run(4, null), Run(5, "trail", day: 0) };

		// Act
		var response = RunComparisons.Calculate(Start, End, runs);

		// Assert
		response.TotalRuns.ShouldBe(2);
		response.Groups.ShouldHaveSingleItem().Sessions.Select(s => s.ActivityId).ShouldBe([1L, 2L]);
	}

	[Fact]
	public void CalculateShouldAnswerNoGroupsForNoRuns()
	{
		// Arrange / Act
		var response = Calculate();

		// Assert
		response.TotalRuns.ShouldBe(0);
		response.Groups.ShouldBeEmpty();
	}

	[Fact]
	public void CalculateShouldKeepASingleSessionWithoutDeltasAndInsufficientData()
	{
		// Arrange / Act
		var group = Calculate(Run(1, "vo2max", fastest1kS: 200m)).Groups.ShouldHaveSingleItem();

		// Assert
		group.Sessions.ShouldHaveSingleItem();
		group.Deltas.ShouldBeNull();
		group.Verdict.ShouldBe(RunComparisonVerdict.InsufficientData);
		group.VerdictSummary.ShouldBeNull();
	}

	[Theory]
	[InlineData(2, 1)]
	[InlineData(5, 1)]
	[InlineData(6, 2)]
	[InlineData(8, 2)]
	[InlineData(9, 3)]
	public void CalculateShouldCompareTheMedianOfTheFirstAndLastThirdsFromSixSessions(int count, int window)
	{
		// Arrange: the average heart rate of session i is 100 + 10 * i.
		var runs = Enumerable.Range(0, count).Select(i => Run(100 + i, "baseRecovery", day: i + 1, avgHrBpm: 100 + (10 * i))).ToArray();
		var firstMedian = 100m + (5m * (window - 1));
		var lastMedian = 100m + (10m * (count - 1)) - (5m * (window - 1));

		// Act
		var deltas = Calculate(runs).Groups.ShouldHaveSingleItem().Deltas.ShouldNotBeNull();

		// Assert
		deltas.WindowSize.ShouldBe(window);
		deltas.AvgHrBpm.ShouldBe(lastMedian - firstMedian);
		deltas.FirstFrom.ShouldBe(Start);
		deltas.FirstTo.ShouldBe(Start.AddDays(window - 1));
		deltas.LastFrom.ShouldBe(Start.AddDays(count - window));
		deltas.LastTo.ShouldBe(Start.AddDays(count - 1));
	}

	[Fact]
	public void CalculateShouldTakeTheSliceMedianOfTheNonNullValuesWhenSessionZeroHasNone()
	{
		// Arrange: six sessions, windows of two; session 0 has no heart rate, so the first median is session 1's alone.
		var runs = Enumerable.Range(0, 6).Select(i => Run(100 + i, "baseRecovery", day: i + 1, avgHrBpm: i == 0 ? null : 100 + (10 * i))).ToArray();

		// Act
		var deltas = Calculate(runs).Groups.ShouldHaveSingleItem().Deltas.ShouldNotBeNull();

		// Assert
		deltas.AvgHrBpm.ShouldBe(35m);
	}

	[Fact]
	public void CalculateShouldLeaveADeltaNullWhenAWindowHasNoValueAndNeverReadItAsZero()
	{
		// Arrange
		var runs = new[] { Run(1, "baseRecovery", day: 1, avgHrBpm: 140), Run(2, "baseRecovery", day: 2) };

		// Act
		var deltas = Calculate(runs).Groups.ShouldHaveSingleItem().Deltas.ShouldNotBeNull();

		// Assert
		(deltas.AvgHrBpm, deltas.MaxHrBpm, deltas.Z4Min, deltas.WPerBpm).ShouldBe((null, null, null, null));
	}

	[Fact]
	public void CalculateShouldKeepMissingZoneSecondsNullAndConvertPresentOnesToMinutes()
	{
		// Arrange
		var runs = new[] { Run(1, "threshold", day: 1), Run(2, "threshold", day: 2, z4S: 0), Run(3, "threshold", day: 3, z4S: 1805) };

		// Act
		var sessions = Calculate(runs).Groups.ShouldHaveSingleItem().Sessions;

		// Assert
		sessions.Select(s => s.Z4Min).ShouldBe([null, 0m, 30.1m]);
	}

	[Fact]
	public void CalculateShouldMapAndRoundASessionAndNeverCarryTheName()
	{
		// Arrange
		var run = Run(
			42,
			"longZ2",
			distanceM: 21097.5m,
			durationS: 7200.4m,
			movingS: 7000.5m,
			avgSpeedMps: 3.125m,
			fastest1kS: 301.25m,
			fastest5kS: 1600.04m,
			avgHrBpm: 141,
			maxHrBpm: 160,
			avgRespiration: 30.25m,
			avgPowerW: 250,
			wPerBpm: 1.775m,
			decouplingPercent: 2.345m,
			trainingLoad: 123.45m);

		// Act
		var session = Calculate(run).Groups.ShouldHaveSingleItem().Sessions.ShouldHaveSingleItem();

		// Assert
		session.ActivityId.ShouldBe(42L);
		session.Date.ShouldBe(Start);
		(session.TypeKey, session.WorkoutRule, session.HrSource).ShouldBe(("running", "Long run", "strap"));
		(session.DistanceKm, session.DurationS, session.AvgPaceSPerKm).ShouldBe((21.10m, 7001m, 320.0m));
		(session.Fastest1kS, session.Fastest5kS).ShouldBe((301.3m, 1600.0m));
		(session.AvgHrBpm, session.MaxHrBpm, session.AvgRespiration, session.AvgPowerW).ShouldBe((141, 160, 30.3m, 250));
		(session.WPerBpm, session.DecouplingPercent, session.TrainingLoad).ShouldBe((1.78m, 2.35m, 123.5m));
		typeof(RunComparisonSessionDto).GetProperties().Select(p => p.Name).ShouldNotContain("Name");
	}

	[Fact]
	public void CalculateShouldFallBackToTheElapsedTimeAndLeaveAMissingPaceNull()
	{
		// Arrange
		var runs = new[] { Run(1, "other", day: 1, durationS: 1800m, avgSpeedMps: 0m), Run(2, "other", day: 2, durationS: null) };

		// Act
		var sessions = Calculate(runs).Groups.ShouldHaveSingleItem().Sessions;

		// Assert
		sessions.Select(s => s.DurationS).ShouldBe([1800m, null]);
		sessions.Select(s => s.AvgPaceSPerKm).ShouldBe([null, null]);
	}

	[Fact]
	public void CalculateShouldFallBackToTheElapsedTimeWhenMovingTimeIsZero()
	{
		// Arrange
		var run = Run(1, "other", distanceM: 5000m, durationS: 1500m, movingS: 0m);

		// Act
		var session = Calculate(run).Groups.ShouldHaveSingleItem().Sessions.ShouldHaveSingleItem();

		// Assert
		session.DurationS.ShouldBe(1500m);
	}

	[Fact]
	public void CalculateShouldDerivePaceFromDurationAndDistanceWhenTheAverageSpeedIsMissing()
	{
		// Arrange
		var run = Run(1, "other", distanceM: 5000m, durationS: 1500m, avgSpeedMps: null);

		// Act
		var session = Calculate(run).Groups.ShouldHaveSingleItem().Sessions.ShouldHaveSingleItem();

		// Assert
		session.AvgPaceSPerKm.ShouldBe(300.0m);
	}

	[Fact]
	public void CalculateShouldDerivePaceFromDurationAndDistanceWhenTheAverageSpeedIsZero()
	{
		// Arrange
		var run = Run(1, "other", distanceM: 5000m, durationS: 1500m, avgSpeedMps: 0m);

		// Act
		var session = Calculate(run).Groups.ShouldHaveSingleItem().Sessions.ShouldHaveSingleItem();

		// Assert
		session.AvgPaceSPerKm.ShouldBe(300.0m);
	}

	[Fact]
	public void CalculateShouldLeavePaceNullWhenTheDistanceIsZero()
	{
		// Arrange: a distance of 0 must never divide; the moving time of 0 falls back to the elapsed time.
		var run = Run(1, "other", distanceM: 0m, durationS: 1500m, movingS: 0m, avgSpeedMps: null);

		// Act
		var session = Calculate(run).Groups.ShouldHaveSingleItem().Sessions.ShouldHaveSingleItem();

		// Assert
		(session.DurationS, session.AvgPaceSPerKm).ShouldBe((1500m, null));
	}

	[Fact]
	public void CalculateShouldRoundAnInexactPaceToOneDecimalOnTheSession()
	{
		// Arrange / Act
		var session = Calculate(Run(1, "other", avgSpeedMps: 3m)).Groups.ShouldHaveSingleItem().Sessions.ShouldHaveSingleItem();

		// Assert
		session.AvgPaceSPerKm.ShouldBe(333.3m);
	}

	[Theory]
	[InlineData(200, 190, 150, 150, RunComparisonVerdict.Improving)]
	[InlineData(200, 190, 150, 152, RunComparisonVerdict.Improving)]
	[InlineData(200, 190, 150, 153, RunComparisonVerdict.Mixed)]
	[InlineData(200, 199, 170, 167, RunComparisonVerdict.Improving)]
	[InlineData(200, 199, 170, 168, RunComparisonVerdict.Mixed)]
	[InlineData(200, 202, 170, 170, RunComparisonVerdict.Regressing)]
	[InlineData(200, 202, 170, 167, RunComparisonVerdict.Mixed)]
	[InlineData(200, 201, 170, 173, RunComparisonVerdict.Regressing)]
	[InlineData(200, 201, 170, 172, RunComparisonVerdict.Mixed)]
	[InlineData(200, 203, 170, 172, RunComparisonVerdict.Regressing)]
	[InlineData(200, 198, 170, 173, RunComparisonVerdict.Mixed)]
	public void CalculateShouldJudgeAHardTypeOnTheFastestKilometreAtTheMaxHeartRate(int first1k, int last1k, int firstMaxHr, int lastMaxHr, RunComparisonVerdict expected)
	{
		// Arrange
		var runs = new[] { Run(1, "intervals", day: 1, fastest1kS: first1k, maxHrBpm: firstMaxHr), Run(2, "intervals", day: 2, fastest1kS: last1k, maxHrBpm: lastMaxHr) };

		// Act
		var group = Calculate(runs).Groups.ShouldHaveSingleItem();

		// Assert
		group.Verdict.ShouldBe(expected);
	}

	[Fact]
	public void CalculateShouldTreatAMissingMaxHeartRateAsNoEvidenceAgainstAHardVerdict()
	{
		// Arrange
		var faster = new[] { Run(1, "sprint", day: 1, fastest1kS: 200), Run(2, "sprint", day: 2, fastest1kS: 190) };
		var same = new[] { Run(1, "sprint", day: 1, fastest1kS: 200), Run(2, "sprint", day: 2, fastest1kS: 200) };

		// Act / Assert
		Calculate(faster).Groups.Single().Verdict.ShouldBe(RunComparisonVerdict.Improving);
		Calculate(same).Groups.Single().Verdict.ShouldBe(RunComparisonVerdict.Mixed);
	}

	[Fact]
	public void CalculateShouldKeepAHardTypeOnInsufficientDataWithoutPeakSplitsEvenWhenTheAveragesMoved()
	{
		// Arrange: no fastest-km split, but pace and heart rate improved a lot.
		var runs = new[] { Run(1, "threshold", day: 1, avgSpeedMps: 3m, avgHrBpm: 160), Run(2, "threshold", day: 2, avgSpeedMps: 4m, avgHrBpm: 150) };

		// Act
		var group = Calculate(runs).Groups.ShouldHaveSingleItem();

		// Assert
		(group.Basis, group.Verdict, group.VerdictSummary).ShouldBe((RunComparisonBasis.Peak, RunComparisonVerdict.InsufficientData, null));
		group.Deltas.ShouldNotBeNull().AvgPaceSPerKm.ShouldBe(-83.3m);
	}

	// Speeds with an exact pace: 4 m/s is 250 s/km and 5 m/s is 200 s/km, so 4 -> 5 is 50 s/km faster.
	[Theory]
	[InlineData(4, 5, 150, 150, null, null, RunComparisonVerdict.Improving)]
	[InlineData(4, 5, 150, 152, null, null, RunComparisonVerdict.Improving)]
	[InlineData(4, 5, 150, 153, null, null, RunComparisonVerdict.Mixed)]
	[InlineData(4, 4, 150, 148, null, null, RunComparisonVerdict.Improving)]
	[InlineData(4, 4, 150, 149, null, null, RunComparisonVerdict.Mixed)]
	[InlineData(4, 4, 150, 153, null, null, RunComparisonVerdict.Regressing)]
	[InlineData(4, 4, 150, 152, null, null, RunComparisonVerdict.Mixed)]
	[InlineData(5, 4, 150, 149, null, null, RunComparisonVerdict.EasierAtSlowerPace)]
	[InlineData(5, 4, 150, 150, 30, 29, RunComparisonVerdict.EasierAtSlowerPace)]
	[InlineData(5, 4, 150, 151, 30, 28, RunComparisonVerdict.EasierAtSlowerPace)]
	[InlineData(5, 4, 150, 150, 30, 30, RunComparisonVerdict.Mixed)]
	[InlineData(5, 4, 150, 150, null, null, RunComparisonVerdict.Mixed)]
	[InlineData(5, 4, 150, 152, 30, 28, RunComparisonVerdict.Regressing)]
	[InlineData(5, 4, 150, 152, null, null, RunComparisonVerdict.Regressing)]
	public void CalculateShouldJudgeASteadyStateTypeOnPaceAndHeartRateWithRespiration(int firstSpeed, int lastSpeed, int firstHr, int lastHr, int? firstRespiration, int? lastRespiration, RunComparisonVerdict expected)
	{
		// Arrange
		var runs = new[]
		{
			Run(1, "baseRecovery", day: 1, avgSpeedMps: firstSpeed, avgHrBpm: firstHr, avgRespiration: firstRespiration),
			Run(2, "baseRecovery", day: 2, avgSpeedMps: lastSpeed, avgHrBpm: lastHr, avgRespiration: lastRespiration),
		};

		// Act
		var group = Calculate(runs).Groups.ShouldHaveSingleItem();

		// Assert
		group.Verdict.ShouldBe(expected);
	}

	[Theory]
	[InlineData(-2.1, 0, RunComparisonVerdict.Improving)]
	[InlineData(-2.1, 2, RunComparisonVerdict.Improving)]
	[InlineData(-2.1, 2.1, RunComparisonVerdict.Mixed)]
	[InlineData(-2, 0, RunComparisonVerdict.Mixed)]
	[InlineData(-2, -2, RunComparisonVerdict.Improving)]
	[InlineData(-1.9, -1.9, RunComparisonVerdict.Mixed)]
	[InlineData(-1.9, -2, RunComparisonVerdict.Improving)]
	[InlineData(0, -2, RunComparisonVerdict.Improving)]
	[InlineData(2, -2, RunComparisonVerdict.Improving)]
	[InlineData(2, 2.9, RunComparisonVerdict.Mixed)]
	[InlineData(2, 3, RunComparisonVerdict.Regressing)]
	[InlineData(0, 3, RunComparisonVerdict.Regressing)]
	[InlineData(2.1, 2, RunComparisonVerdict.Regressing)]
	[InlineData(2, 2, RunComparisonVerdict.Mixed)]
	[InlineData(2.1, 1.9, RunComparisonVerdict.Mixed)]
	[InlineData(2.1, -1, RunComparisonVerdict.EasierAtSlowerPace)]
	[InlineData(2, -1, RunComparisonVerdict.Mixed)]
	[InlineData(1.5, 0, RunComparisonVerdict.Mixed)]
	[InlineData(-1.5, 0, RunComparisonVerdict.Mixed)]
	public void JudgeShouldKeepATwoSecondDeadBandOnTheSteadyStatePace(double pace, double hr, RunComparisonVerdict expected)
	{
		// Arrange / Act
		var verdict = RunComparisons.Judge(RunComparisonBasis.SteadyState, (decimal)pace, null, (decimal)hr, null, null);

		// Assert
		verdict.ShouldBe(expected);
	}

	[Theory]
	[InlineData(null, -2.0, RunComparisonVerdict.Mixed)]
	[InlineData(null, null, RunComparisonVerdict.Mixed)]
	[InlineData(1.9, -2.0, RunComparisonVerdict.EasierAtSlowerPace)]
	[InlineData(-1.0, null, RunComparisonVerdict.EasierAtSlowerPace)]
	[InlineData(2.0, -2.0, RunComparisonVerdict.Regressing)]
	public void JudgeShouldNeedAHeartRateDeltaBelowTwoForEasierAtSlowerPace(double? hr, double? respiration, RunComparisonVerdict expected)
	{
		// Arrange / Act
		var verdict = RunComparisons.Judge(RunComparisonBasis.SteadyState, 10m, null, (decimal?)hr, null, (decimal?)respiration);

		// Assert
		verdict.ShouldBe(expected);
	}

	[Fact]
	public void CalculateShouldNotCallASlowerRunEasierWithoutAHeartRate()
	{
		// Arrange
		var runs = new[] { Run(1, "baseRecovery", day: 1, avgSpeedMps: 5, avgRespiration: 30), Run(2, "baseRecovery", day: 2, avgSpeedMps: 4, avgRespiration: 28) };

		// Act
		var group = Calculate(runs).Groups.ShouldHaveSingleItem();

		// Assert
		group.Verdict.ShouldBe(RunComparisonVerdict.Mixed);
	}

	[Theory]
	[InlineData(-2, 0, RunComparisonVerdict.Improving)]
	[InlineData(-1.9, 0, RunComparisonVerdict.Mixed)]
	[InlineData(-1.9, -3, RunComparisonVerdict.Improving)]
	[InlineData(-2, 2.1, RunComparisonVerdict.Mixed)]
	[InlineData(2, 0, RunComparisonVerdict.Regressing)]
	[InlineData(1.9, 0, RunComparisonVerdict.Mixed)]
	[InlineData(1.9, 3, RunComparisonVerdict.Regressing)]
	[InlineData(2, -2.1, RunComparisonVerdict.Mixed)]
	[InlineData(2, -2, RunComparisonVerdict.Regressing)]
	public void JudgeShouldKeepTheTwoSecondEdgesOnThePeakFastestKilometre(double fastest, double maxHr, RunComparisonVerdict expected)
	{
		// Arrange / Act
		var verdict = RunComparisons.Judge(RunComparisonBasis.Peak, null, (decimal)fastest, null, (decimal)maxHr, null);

		// Assert
		verdict.ShouldBe(expected);
	}

	[Fact]
	public void CalculateShouldAnswerInsufficientDataForASteadyStateTypeWithoutAPace()
	{
		// Arrange
		var runs = new[] { Run(1, "trail", day: 1, avgHrBpm: 150), Run(2, "trail", day: 2, avgHrBpm: 140) };

		// Act
		var group = Calculate(runs).Groups.ShouldHaveSingleItem();

		// Assert
		(group.Verdict, group.VerdictSummary).ShouldBe((RunComparisonVerdict.InsufficientData, null));
	}

	[Fact]
	public void CalculateShouldSummariseAPeakVerdictFromTheRoundedDeltasInBasisOrder()
	{
		// Arrange
		var runs = new[] { Run(1, "vo2max", day: 1, fastest1kS: 210.04m, maxHrBpm: 180), Run(2, "vo2max", day: 2, fastest1kS: 205m, maxHrBpm: 178) };

		// Act
		var group = Calculate(runs).Groups.ShouldHaveSingleItem();

		// Assert
		group.VerdictSummary.ShouldBe("fastest 1 km -5.0 s, max HR -2.0 bpm (first 1 vs last 1 of 2)");
	}

	[Fact]
	public void CalculateShouldSummariseASteadyStateVerdictSkippingNullDeltas()
	{
		// Arrange: respiration is missing in the last window, so it is left out; 8 sessions give windows of 2.
		var runs = Enumerable.Range(0, 8).Select(i => Run(100 + i, "longZ2", day: i + 1, avgSpeedMps: i < 4 ? 4m : 5m, avgHrBpm: i < 4 ? 150 : 152, avgRespiration: i < 4 ? 30m : null)).ToArray();

		// Act
		var group = Calculate(runs).Groups.ShouldHaveSingleItem();

		// Assert
		group.VerdictSummary.ShouldBe("pace -50.0 s/km, avg HR +2.0 bpm (first 2 vs last 2 of 8)");
	}

	[Fact]
	public void CalculateShouldIsolateTreadmillsOnTheHeartRateBasisWithoutAPaceVerdict()
	{
		// Arrange
		var runs = new[] { Run(1, "treadmill", day: 1, avgSpeedMps: 3m, avgHrBpm: 150, fastest1kS: 250m), Run(2, "treadmill", day: 2, avgSpeedMps: 4m, avgHrBpm: 145, fastest1kS: 240m) };

		// Act
		var group = Calculate(runs).Groups.ShouldHaveSingleItem();

		// Assert
		group.WorkoutType.ShouldBe(WorkoutType.Treadmill);
		group.Basis.ShouldBe(RunComparisonBasis.HeartRate);
		group.Verdict.ShouldBe(RunComparisonVerdict.InsufficientData);
		group.VerdictSummary.ShouldBeNull();
		group.Deltas.ShouldNotBeNull();
		(group.Deltas.AvgPaceSPerKm, group.Deltas.Fastest1kS, group.Deltas.Fastest5kS).ShouldBe((null, null, null));
		group.Deltas.AvgHrBpm.ShouldBe(-5m);
	}

	[Fact]
	public void CalculateShouldKeepASingleTreadmillRunWithoutDeltas()
	{
		// Arrange / Act
		var group = Calculate(Run(1, "treadmill")).Groups.ShouldHaveSingleItem();

		// Assert
		group.Basis.ShouldBe(RunComparisonBasis.HeartRate);
		group.Deltas.ShouldBeNull();
		group.Verdict.ShouldBe(RunComparisonVerdict.InsufficientData);
		group.VerdictSummary.ShouldBeNull();
	}

	[Fact]
	public void CalculateShouldCountTreadmillRunsAmongTheTotalRuns()
	{
		// Arrange / Act
		var response = Calculate(Run(1, "treadmill"), Run(2, "longZ2"));

		// Assert
		response.TotalRuns.ShouldBe(2);
	}

	[Theory]
	[InlineData("intervals", "optical", true)]
	[InlineData("threshold", "unknown", true)]
	[InlineData("vo2max", "optical", true)]
	[InlineData("intervals", "strap", false)]
	[InlineData("longZ2", "optical", false)]
	[InlineData("sprint", "optical", false)]
	public void CalculateShouldFlagOnlyNonStrapHardRuns(string workoutType, string hrSource, bool flagged)
	{
		// Arrange
		var run = Run(1, workoutType, hrSource: hrSource);

		// Act
		var session = Calculate(run).Groups.ShouldHaveSingleItem().Sessions.ShouldHaveSingleItem();

		// Assert
		session.HrSourceFlagged.ShouldBe(flagged);
	}

	[Fact]
	public void CalculateShouldExposeCadenceLockExcludedMinutesToOneDecimal()
	{
		// Arrange
		var run = Run(1, "longZ2", cadenceLockExcludedS: 95);

		// Act
		var session = Calculate(run).Groups.ShouldHaveSingleItem().Sessions.ShouldHaveSingleItem();

		// Assert
		session.CadenceLockExcludedMin.ShouldBe(1.6m);
	}

	private static RunComparisonsResponse Calculate(params RunFacts[] runs) => RunComparisons.Calculate(Start, End, runs);
	private static RunFacts Run(
		long id,
		string? workoutType,
		int day = 1,
		decimal? distanceM = null,
		decimal? durationS = null,
		decimal? movingS = null,
		decimal? avgSpeedMps = null,
		decimal? fastest1kS = null,
		decimal? fastest5kS = null,
		int? avgHrBpm = null,
		int? maxHrBpm = null,
		int? z4S = null,
		decimal? avgRespiration = null,
		int? avgPowerW = null,
		decimal? wPerBpm = null,
		decimal? decouplingPercent = null,
		decimal? trainingLoad = null,
		string hrSource = "strap",
		int? cadenceLockExcludedS = null) => new()
		{
			ActivityId = id,
			StartTimeLocal = Start.AddDays(day - 1).ToDateTime(new TimeOnly(7, 30)),
			Date = Start.AddDays(day - 1),
			TypeKey = "running",
			WorkoutType = workoutType,
			WorkoutRule = workoutType is null ? null : "Long run",
			HrSource = hrSource,
			DistanceM = distanceM,
			DurationS = durationS,
			MovingS = movingS,
			AvgSpeedMps = avgSpeedMps,
			Fastest1kS = fastest1kS,
			Fastest5kS = fastest5kS,
			AvgHrBpm = avgHrBpm,
			MaxHrBpm = maxHrBpm,
			Z4S = z4S,
			AvgRespiration = avgRespiration,
			AvgPowerW = avgPowerW,
			WPerBpm = wPerBpm,
			DecouplingPercent = decouplingPercent,
			TrainingLoad = trainingLoad,
			CadenceLockExcludedS = cadenceLockExcludedS,
		};
}
