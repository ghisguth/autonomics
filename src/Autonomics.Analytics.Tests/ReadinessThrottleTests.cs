using Autonomics.Models;

using Shouldly;

using Xunit;

namespace Autonomics.Analytics.Tests;

public sealed class ReadinessThrottleTests
{
	private const string GreenDirective = "Z4/Z5 work cleared, 100% strength volume.";
	private const string GreenShortSleepDirective = "Threshold and 100% strength cleared; hold intervals (short sleep).";
	private const string GreenHrvFallingDirective = "Threshold and 100% strength cleared; hold intervals (HRV falling).";
	private const string GreenBothDirective = "Threshold and 100% strength cleared; hold intervals (short sleep, HRV falling).";
	private const string GreenAllDirective = "Threshold and 100% strength cleared; hold intervals (short sleep, HRV falling, HRV below interval floor).";
	private const string GreenFloorDirective = "Threshold and 100% strength cleared; hold intervals (HRV below interval floor).";
	private const string RedDirective = "Z1/Z2 cardio only, about 30% fewer working sets (3 to 2) at the same working weights.";
	private const string GreenDeloadDirective = "Z4/Z5 work cleared; deload week (2 sets, 3–4 RIR).";
	private const string GreenShortSleepDeloadDirective = "Threshold cleared, hold intervals (short sleep); deload week (2 sets, 3–4 RIR).";
	private const string RedDeloadDirective = "Z1/Z2 cardio only; deload week (2 sets, 3–4 RIR).";

	private static readonly DateOnly Today = new(2026, 3, 10);

	private static readonly double?[] Flat = [60, 60, 60, 60, 60];
	private static readonly double?[] Dip = [60, 60, 60, 60, 10];

	[Fact]
	public void SleepFloorShouldBeTheLinearPercentileBetweenClosestRanks()
	{
		// Arrange
		var days = Series(Today, sleep: [1, 2, 3, 4, 5]);

		// Act
		var day = Evaluate(days, Settings());

		// Assert
		Near(day.Sleep.Threshold, 1.8);
		Near(day.Sleep.Baseline, 3.0);
		day.Sleep.BaselineCount.ShouldBe(5);
		Near(day.Sleep.Value, 5.0);
		day.Sleep.Verdict.ShouldBe(ThrottleVerdict.Clear);
	}

	[Theory]
	[InlineData(10, ThrottleVerdict.Clear)]
	[InlineData(5, ThrottleVerdict.Fired)]
	public void SleepShouldFireOnlyStrictlyBelowTheFloor(double latest, ThrottleVerdict expected)
	{
		// Arrange
		var days = Series(Today, sleep: [10, 20, 30, 40, latest]);

		// Act
		var day = Evaluate(days, Settings());

		// Assert
		day.Sleep.Verdict.ShouldBe(expected);
	}

	[Fact]
	public void SleepAverageShouldSkipMissingCellsAndMissingDays()
	{
		// Arrange: the middle day has no row at all, the day before has a null cell.
		var days = new List<ThrottleDay>
		{
			new(Today.AddDays(-4), SleepScore: 60),
			new(Today.AddDays(-3), SleepScore: 60),
			new(Today.AddDays(-2), SleepScore: 60),
			new(Today.AddDays(-1), SleepScore: null),
			new(Today, SleepScore: 40),
		};

		// Act
		var day = Evaluate(days, Settings(sleepAverageDays: 3));

		// Assert
		Near(day.Sleep.Value, 50.0);
		day.Sleep.BaselineCount.ShouldBe(4);
	}

	[Fact]
	public void HrvThresholdShouldUseTheSampleStandardDeviation()
	{
		// Arrange: mean 5, sum of squares 32 over n - 1 = 7.
		var days = Series(Today, hrv: [2, 4, 4, 4, 5, 5, 7, 9]);

		// Act
		var day = Evaluate(days, Settings(baselineDays: 8, minimumBaselineDays: 8));

		// Assert
		Near(day.Hrv.Baseline, 5.0);
		Near(day.Hrv.Threshold, 5.0 - Math.Sqrt(32.0 / 7.0));
		Near(day.Hrv.Value, 9.0);
	}

	[Theory]
	[InlineData(25, ThrottleVerdict.Clear, ThrottleCondition.Green)]
	[InlineData(24, ThrottleVerdict.Fired, ThrottleCondition.Red)]
	public void HrvAverageShouldFireOnlyStrictlyBelowTheThreshold(double latest, ThrottleVerdict expected, ThrottleCondition condition)
	{
		// Arrange: with a multiplier of 0 the threshold is the baseline mean, 25 and 24.8.
		var days = Series(Today, hrv: [10, 20, 30, 40, latest], sleep: Flat);

		// Act
		var day = Evaluate(days, Settings(hrvSdMultiplier: 0));

		// Assert
		day.Hrv.Verdict.ShouldBe(expected);
		day.Condition.ShouldBe(condition);
	}

	[Fact]
	public void ConfiguredSdMultiplierShouldFlipAVerdict()
	{
		// Arrange
		var days = Series(Today, hrv: [10, 20, 30, 40, 22], sleep: Flat);

		// Act
		var atZero = Evaluate(days, Settings(hrvSdMultiplier: 0));
		var atOne = Evaluate(days, Settings(hrvSdMultiplier: 1));

		// Assert
		atZero.Hrv.Verdict.ShouldBe(ThrottleVerdict.Fired);
		atOne.Hrv.Verdict.ShouldBe(ThrottleVerdict.Clear);
		atOne.Hrv.Threshold!.Value.ShouldBeLessThan(atZero.Hrv.Threshold!.Value);
	}

	[Theory]
	[InlineData(2, ThrottleVerdict.Clear)]
	[InlineData(3, ThrottleVerdict.Fired)]
	public void HrvStatusShouldFireFromThreeLowDaysOfFive(int lowDays, ThrottleVerdict expected)
	{
		// Arrange: a flat HRV never fires the average rule, so only the status rule decides.
		string?[] statuses = ["LOW", "UNBALANCED", "POOR", "BALANCED", "BALANCED"];
		string?[] window = [.. statuses.Select((s, i) => i < lowDays ? s : "BALANCED")];
		var days = Series(Today, hrv: Flat, status: window, sleep: Flat);

		// Act
		var day = Evaluate(days, Settings());

		// Assert
		day.Hrv.Verdict.ShouldBe(expected);
		day.Hrv.LowStatusDays.ShouldBe(lowDays);
		day.Condition.ShouldBe(expected == ThrottleVerdict.Fired ? ThrottleCondition.Red : ThrottleCondition.Green);
	}

	[Fact]
	public void HrvStatusNoneAndNullShouldNotCountAndAnAbsentStatusIsNull()
	{
		// Arrange
		var withNone = Series(Today, hrv: Flat, status: ["LOW", "LOW", "NONE", null, "BALANCED"], sleep: Flat);
		var withoutAny = Series(Today, hrv: Flat, status: ["NONE", null, null, null, "NONE"], sleep: Flat);

		// Act
		var counted = Evaluate(withNone, Settings());
		var absent = Evaluate(withoutAny, Settings());

		// Assert
		counted.Hrv.LowStatusDays.ShouldBe(2);
		counted.Hrv.Verdict.ShouldBe(ThrottleVerdict.Clear);
		absent.Hrv.LowStatusDays.ShouldBeNull();
		absent.Hrv.Verdict.ShouldBe(ThrottleVerdict.Clear);
		absent.Sleep.LowStatusDays.ShouldBeNull();
		absent.Readiness.LowStatusDays.ShouldBeNull();
	}

	[Fact]
	public void HrvStatusRuleShouldFireWithoutABaseline()
	{
		// Arrange: only the five status days exist, so no baseline (minimum 6) and no average rule.
		var days = Series(Today, hrv: Flat, status: ["LOW", "LOW", "LOW", "BALANCED", "BALANCED"], sleep: Flat);

		// Act
		var day = Evaluate(days, Settings(minimumBaselineDays: 6, baselineDays: 6));

		// Assert
		day.Hrv.Verdict.ShouldBe(ThrottleVerdict.Fired);
		day.Hrv.Baseline.ShouldBeNull();
		day.Hrv.Threshold.ShouldBeNull();
		day.Hrv.BaselineCount.ShouldBe(5);
	}

	[Fact]
	public void SleepAloneShouldBeGreen()
	{
		// Arrange
		var days = Series(Today, hrv: Flat, sleep: Dip, readiness: Flat);

		// Act
		var day = Evaluate(days, Settings());

		// Assert
		day.Sleep.Verdict.ShouldBe(ThrottleVerdict.Fired);
		day.Hrv.Verdict.ShouldBe(ThrottleVerdict.Clear);
		day.Readiness.Verdict.ShouldBe(ThrottleVerdict.Clear);
		day.Condition.ShouldBe(ThrottleCondition.Green);
		day.Directive.ShouldBe(GreenDirective);
	}

	[Fact]
	public void SleepAndReadinessTogetherShouldBeRed()
	{
		// Arrange
		var days = Series(Today, hrv: Flat, sleep: Dip, readiness: Dip);

		// Act
		var day = Evaluate(days, Settings());

		// Assert
		day.Sleep.Verdict.ShouldBe(ThrottleVerdict.Fired);
		day.Readiness.Verdict.ShouldBe(ThrottleVerdict.Fired);
		day.Hrv.Verdict.ShouldBe(ThrottleVerdict.Clear);
		day.Condition.ShouldBe(ThrottleCondition.Red);
		day.Directive.ShouldBe(RedDirective);
	}

	[Fact]
	public void HrvAloneShouldBeRed()
	{
		// Arrange
		var days = Series(Today, hrv: [50, 50, 50, 50, 10], sleep: Flat, readiness: Flat);

		// Act
		var day = Evaluate(days, Settings());

		// Assert
		day.Hrv.Verdict.ShouldBe(ThrottleVerdict.Fired);
		day.Condition.ShouldBe(ThrottleCondition.Red);
	}

	[Fact]
	public void ReadinessBelowTheFloorButRisingShouldBeClear()
	{
		// Arrange: sixteen good days, then four low ones; the 2-day average 12.5 is far below the floor but above yesterday's 11.5.
		double?[] rising = [.. Enumerable.Repeat<double?>(50, 16), 10, 11, 12, 13];
		var days = Series(Today, hrv: [.. Enumerable.Repeat<double?>(60, 20)], readiness: rising);

		// Act
		var day = Evaluate(days, Settings(baselineDays: 20, minimumBaselineDays: 20, readinessAverageDays: 2));

		// Assert
		Near(day.Readiness.Value, 12.5);
		Near(day.Readiness.PreviousValue, 11.5);
		day.Readiness.Threshold!.Value.ShouldBeGreaterThan(day.Readiness.Value!.Value);
		day.Readiness.Verdict.ShouldBe(ThrottleVerdict.Clear);
	}

	[Fact]
	public void ReadinessBelowTheFloorAndFallingShouldFire()
	{
		// Arrange
		double?[] falling = [.. Enumerable.Repeat<double?>(50, 16), 13, 12, 11, 10];
		var days = Series(Today, hrv: [.. Enumerable.Repeat<double?>(60, 20)], readiness: falling);

		// Act
		var day = Evaluate(days, Settings(baselineDays: 20, minimumBaselineDays: 20, readinessAverageDays: 2));

		// Assert
		Near(day.Readiness.Value, 10.5);
		Near(day.Readiness.PreviousValue, 11.5);
		day.Readiness.Verdict.ShouldBe(ThrottleVerdict.Fired);
		day.Hrv.PreviousValue.ShouldBeNull();
		day.Sleep.PreviousValue.ShouldBeNull();
	}

	[Fact]
	public void ReadinessWithoutAPreviousAverageShouldNotCountAsFalling()
	{
		// Arrange: today's 10 is far below the floor, but yesterday has no value, so there is nothing to fall from.
		double?[] readiness = [50, 50, 50, 50, 50, 50, 50, 50, null, 10];
		var days = Series(Today, readiness: readiness);

		// Act
		var day = Evaluate(days, Settings(baselineDays: 10, minimumBaselineDays: 5));

		// Assert
		day.Readiness.PreviousValue.ShouldBeNull();
		day.Readiness.Threshold!.Value.ShouldBeGreaterThan(day.Readiness.Value!.Value);
		day.Readiness.Verdict.ShouldBe(ThrottleVerdict.Clear);
	}

	[Fact]
	public void FewerEvaluableSignalsThanMinimumShouldBeUnknownWithoutDirective()
	{
		// Arrange: only HRV has data.
		var days = Series(Today, hrv: [50, 50, 50, 50, 10]);

		// Act
		var unknown = Evaluate(days, Settings());
		var green = Evaluate(Series(Today, hrv: Flat), Settings(minimumSignals: 1));
		var red = Evaluate(days, Settings(minimumSignals: 1));

		// Assert
		unknown.Condition.ShouldBe(ThrottleCondition.Unknown);
		unknown.Directive.ShouldBeNull();
		unknown.Hrv.Verdict.ShouldBe(ThrottleVerdict.Fired);
		unknown.Sleep.Verdict.ShouldBe(ThrottleVerdict.NoData);
		green.Condition.ShouldBe(ThrottleCondition.Green);
		red.Condition.ShouldBe(ThrottleCondition.Red);
	}

	[Theory]
	[InlineData(5, ThrottleVerdict.Clear)]
	[InlineData(6, ThrottleVerdict.NoData)]
	public void ABaselineShorterThanTheMinimumShouldBeNoData(int minimumBaselineDays, ThrottleVerdict expected)
	{
		// Arrange: five days of every signal in a 10-day window.
		var days = Series(Today, hrv: Flat, sleep: Flat, readiness: Flat);

		// Act
		var day = Evaluate(days, Settings(baselineDays: 10, minimumBaselineDays: minimumBaselineDays));

		// Assert
		day.Sleep.Verdict.ShouldBe(expected);
		day.Sleep.BaselineCount.ShouldBe(5);
		Near(day.Sleep.Value, 60.0);
		if (expected == ThrottleVerdict.NoData)
		{
			day.Sleep.Baseline.ShouldBeNull();
			day.Sleep.Threshold.ShouldBeNull();
			day.Condition.ShouldBe(ThrottleCondition.Unknown);
		}
		else
		{
			Near(day.Sleep.Baseline, 60.0);
		}
	}

	[Fact]
	public void ARangeShouldHaveOneEntryPerCalendarDayEvenAcrossGaps()
	{
		// Arrange: rows on three of the six days; a day without a row has no 1-day average, so it is unknown.
		var days = new List<ThrottleDay>
		{
			new(Today.AddDays(-1), 50, SleepScore: 60, ReadinessScore: 60),
			new(Today.AddDays(-5), 50, SleepScore: 60, ReadinessScore: 60),
			new(Today.AddDays(-4), 50, SleepScore: 60, ReadinessScore: 60),
		};
		var from = Today.AddDays(-5);

		// Act
		var range = new ReadinessThrottle(Settings(baselineDays: 5, minimumBaselineDays: 2)).Evaluate(days, [], from, Today);

		// Assert
		range.Select(d => d.Date).ShouldBe(Enumerable.Range(0, 6).Select(i => from.AddDays(i)).ToList());
		range.Select(d => d.Condition).ShouldBe(
		[
			ThrottleCondition.Unknown,
			ThrottleCondition.Green,
			ThrottleCondition.Unknown,
			ThrottleCondition.Unknown,
			ThrottleCondition.Green,
			ThrottleCondition.Unknown,
		]);
	}

	[Fact]
	public void LatestOvernightDateShouldBeTheNewestDayWithAnOvernightValue()
	{
		// Arrange: 2026-03-06 and 2026-03-07 have an overnight value each; the newest row, 2026-03-08, has none.
		var from = new DateOnly(2026, 3, 5);
		var days = new List<ThrottleDay>
		{
			new(from.AddDays(1), HrvLastNightMs: 60),
			new(from.AddDays(2), SleepScore: 70),
			new(from.AddDays(3)),
		};

		// Act
		var range = new ReadinessThrottle(Settings()).Evaluate(days, [], from, from.AddDays(4));

		// Assert: each judged day carries the newest overnight day on or before it; a day with its own data carries its own date.
		range.Select(d => d.LatestOvernightDate).ShouldBe(
		[
			null,
			from.AddDays(1),
			from.AddDays(2),
			from.AddDays(2),
			from.AddDays(2),
		]);

		// A range whose rows all lack an overnight value has none to report.
		var empty = new ReadinessThrottle(Settings()).Evaluate([new ThrottleDay(from.AddDays(1))], [], from, from.AddDays(4));
		empty.Select(d => d.LatestOvernightDate).ShouldBe([null, null, null, null, null]);
	}

	[Fact]
	public void EvaluateShouldRejectMissingInputsAndAReversedRange()
	{
		// Arrange
		var throttle = new ReadinessThrottle(new ThrottleSettings());

		// Act / Assert
		Should.Throw<ArgumentNullException>(() => throttle.Evaluate(null!, [], Today, Today));
		Should.Throw<ArgumentNullException>(() => throttle.Evaluate([], null!, Today, Today));
		Should.Throw<ArgumentNullException>(() => new ReadinessThrottle(null!));
		Should.Throw<ArgumentException>(() => throttle.Evaluate([], [], Today, Today.AddDays(-1)));
	}

	[Fact]
	public void ShortSleepShouldFireOnAShortNightAndGateIntervalsOnGreenDays()
	{
		// Arrange
		var days = Series(Today, hrv: Flat, sleep: Flat, readiness: Flat, sleepS: [25200, 16200]);

		// Act
		var day = Evaluate(days, Settings());

		// Assert
		day.Condition.ShouldBe(ThrottleCondition.Green);
		day.Directive.ShouldBe(GreenShortSleepDirective);
		day.ShortSleep.Verdict.ShouldBe(ThrottleVerdict.Fired);
		day.ShortSleep.ShortestSleepS.ShouldBe(16200);
		day.ShortSleep.NightsInWindow.ShouldBe(2);
	}

	[Fact]
	public void ShortSleepShouldBeClearWhenAllNightsInWindowMeetTheThreshold()
	{
		// Arrange
		var days = Series(Today, hrv: Flat, sleep: Flat, readiness: Flat, sleepS: [25200, 21600]);

		// Act
		var day = Evaluate(days, Settings());

		// Assert
		day.Condition.ShouldBe(ThrottleCondition.Green);
		day.Directive.ShouldBe(GreenDirective);
		day.ShortSleep.Verdict.ShouldBe(ThrottleVerdict.Clear);
		day.ShortSleep.ShortestSleepS.ShouldBe(21600);
		day.ShortSleep.NightsInWindow.ShouldBe(2);
	}

	[Fact]
	public void ShortSleepShouldBeNoDataWhenNoSleepDurationExists()
	{
		// Arrange
		var days = Series(Today, hrv: Flat, sleep: Flat, readiness: Flat);

		// Act
		var day = Evaluate(days, Settings());

		// Assert
		day.Condition.ShouldBe(ThrottleCondition.Green);
		day.Directive.ShouldBe(GreenDirective);
		day.ShortSleep.Verdict.ShouldBe(ThrottleVerdict.NoData);
		day.ShortSleep.ShortestSleepS.ShouldBeNull();
		day.ShortSleep.NightsInWindow.ShouldBe(0);
	}

	[Fact]
	public void ShortSleepShouldSkipNullCellsAndMissingDays()
	{
		// Arrange: yesterday has a null sleep duration; in the second series yesterday has no row at all.
		var withNull = new List<ThrottleDay>
		{
			new(Today.AddDays(-1), SleepS: null),
			new(Today, SleepS: 25200),
		};
		var withMissingDay = new List<ThrottleDay>
		{
			new(Today, SleepS: 25200),
		};

		// Act
		var nullDay = Evaluate(withNull, Settings());
		var missingDay = Evaluate(withMissingDay, Settings());

		// Assert
		nullDay.ShortSleep.Verdict.ShouldBe(ThrottleVerdict.NoData);
		nullDay.ShortSleep.ShortestSleepS.ShouldBe(25200);
		nullDay.ShortSleep.NightsInWindow.ShouldBe(1);
		missingDay.ShortSleep.Verdict.ShouldBe(ThrottleVerdict.NoData);
		missingDay.ShortSleep.ShortestSleepS.ShouldBe(25200);
		missingDay.ShortSleep.NightsInWindow.ShouldBe(1);
	}

	[Theory]
	[InlineData(18000, ThrottleVerdict.Clear)]
	[InlineData(17999, ThrottleVerdict.Fired)]
	public void ShortSleepShouldFireOnlyStrictlyBelowTheThreshold(int latestSleepS, ThrottleVerdict expected)
	{
		// Arrange
		var days = Series(Today, hrv: Flat, sleep: Flat, readiness: Flat, sleepS: [25200, latestSleepS]);

		// Act
		var day = Evaluate(days, Settings(shortSleepHours: 5.0, shortSleepNights: 2));

		// Assert
		day.ShortSleep.Verdict.ShouldBe(expected);
		day.ShortSleep.ShortestSleepS.ShouldBe(latestSleepS);
		day.ShortSleep.NightsInWindow.ShouldBe(2);
	}

	[Fact]
	public void ShortSleepThresholdShouldRoundToWholeSecondsBeforeComparing()
	{
		// Arrange: 8.3 h is 29880.000000000004 s in double, so a night of exactly 29880 s fires without rounding.
		var days = Series(Today, hrv: Flat, sleep: Flat, readiness: Flat, sleepS: [29880, 29880]);

		// Act
		var day = Evaluate(days, Settings(shortSleepHours: 8.3, shortSleepNights: 2));

		// Assert
		day.ShortSleep.Verdict.ShouldBe(ThrottleVerdict.Clear);
		day.ShortSleep.ShortestSleepS.ShouldBe(29880);
	}

	[Fact]
	public void ShortSleepNightsShouldWidenTheWindow()
	{
		// Arrange: the short night is two days ago, outside a 2-night window and inside a 3-night window.
		var days = Series(Today, hrv: Flat, sleep: Flat, readiness: Flat, sleepS: [15000, 25200, 25200]);

		// Act
		var twoNights = Evaluate(days, Settings(shortSleepNights: 2));
		var threeNights = Evaluate(days, Settings(shortSleepNights: 3));

		// Assert
		twoNights.ShortSleep.Verdict.ShouldBe(ThrottleVerdict.Clear);
		twoNights.ShortSleep.ShortestSleepS.ShouldBe(25200);
		twoNights.ShortSleep.NightsInWindow.ShouldBe(2);
		threeNights.ShortSleep.Verdict.ShouldBe(ThrottleVerdict.Fired);
		threeNights.ShortSleep.ShortestSleepS.ShouldBe(15000);
		threeNights.ShortSleep.NightsInWindow.ShouldBe(3);
	}

	[Fact]
	public void ShortSleepOnARedDayShouldKeepRedAndRedDirective()
	{
		// Arrange
		var days = Series(Today, hrv: [50, 50, 50, 50, 10], sleep: Flat, readiness: Flat, sleepS: [25200, 15000]);

		// Act
		var day = Evaluate(days, Settings());

		// Assert
		day.Condition.ShouldBe(ThrottleCondition.Red);
		day.Directive.ShouldBe(RedDirective);
		day.ShortSleep.Verdict.ShouldBe(ThrottleVerdict.Fired);
		day.ShortSleep.ShortestSleepS.ShouldBe(15000);
	}

	[Fact]
	public void ShortSleepAloneShouldStayUnknownAndNeverCountTowardMinimumSignals()
	{
		// Arrange: only sleep duration exists, even with minimumSignals set to 1.
		var days = Series(Today, sleepS: [25200, 15000]);

		// Act
		var day = Evaluate(days, Settings(minimumSignals: 1));

		// Assert
		day.Condition.ShouldBe(ThrottleCondition.Unknown);
		day.Directive.ShouldBeNull();
		day.ShortSleep.Verdict.ShouldBe(ThrottleVerdict.Fired);
		day.ShortSleep.ShortestSleepS.ShouldBe(15000);
		day.ShortSleep.NightsInWindow.ShouldBe(2);
	}

	[Fact]
	public void ShortSleepWorkedExampleShouldMatchExpectedVerdictsOverFiveDays()
	{
		// Arrange: 2026-12-06..10 with 7.77, 3.85, 4.22, 5.52, 6.23 h (whole seconds); Dec 5 is absent.
		var from = new DateOnly(2026, 12, 6);
		var to = new DateOnly(2026, 12, 10);
		var days = new List<ThrottleDay>
		{
			new(new DateOnly(2026, 12, 6), SleepS: 27972),
			new(new DateOnly(2026, 12, 7), SleepS: 13860),
			new(new DateOnly(2026, 12, 8), SleepS: 15192),
			new(new DateOnly(2026, 12, 9), SleepS: 19872),
			new(new DateOnly(2026, 12, 10), SleepS: 22428),
		};

		// Act
		var range = new ReadinessThrottle(new ThrottleSettings()).Evaluate(days, [], from, to);

		// Assert
		range.Select(d => (d.Date, d.ShortSleep.Verdict, d.ShortSleep.ShortestSleepS, d.ShortSleep.NightsInWindow)).ShouldBe(
		[
			(new DateOnly(2026, 12, 6), ThrottleVerdict.NoData, 27972, 1),
			(new DateOnly(2026, 12, 7), ThrottleVerdict.Fired, 13860, 2),
			(new DateOnly(2026, 12, 8), ThrottleVerdict.Fired, 13860, 2),
			(new DateOnly(2026, 12, 9), ThrottleVerdict.Fired, 15192, 2),
			(new DateOnly(2026, 12, 10), ThrottleVerdict.Clear, 19872, 2),
		]);
	}

	[Fact]
	public void HrvFallingShouldHoldIntervalsOnGreenWhenTheAverageFallsAndLastNightIsUnderTheFloor()
	{
		// Arrange: the baseline rests on 40s and 60s; the last six days slide from 58 to 20, so the 7-day average
		// falls by more than half the baseline SD while last night sits under the HRV floor.
		double?[] steady = [.. Enumerable.Repeat<double?>(60, 26)];
		double?[] hrv = [.. Enumerable.Repeat<double?>(60, 6), 40, 60, 40, 60, 40, 60, 40, 60, .. Enumerable.Repeat<double?>(60, 5), .. Enumerable.Repeat<double?>(58, 6), 20];
		var days = Series(Today, hrv: hrv, sleep: steady, readiness: steady);

		// Act
		var day = Evaluate(days, Settings(baselineDays: 20, minimumBaselineDays: 20, hrvAverageDays: 7, hrvFallingDays: 5));

		// Assert
		day.HrvFalling.Verdict.ShouldBe(ThrottleVerdict.Fired);
		Near(day.HrvFalling.PreviousValue, 416.0 / 7.0);
		Near(day.Hrv.Value, 368.0 / 7.0);
		day.HrvFalling.LastNightMs.ShouldBe(20);
		day.HrvFalling.DropThreshold!.Value.ShouldBeGreaterThan(0);
		day.HrvFalling.DropThreshold!.Value.ShouldBeLessThan(day.HrvFalling.PreviousValue!.Value - day.Hrv.Value!.Value);
		day.HrvFalling.LastNightMs!.Value.ShouldBeLessThan(day.Hrv.Threshold!.Value);
		day.Hrv.Verdict.ShouldBe(ThrottleVerdict.Clear);
		day.Condition.ShouldBe(ThrottleCondition.Green);
		day.Directive.ShouldBe(GreenHrvFallingDirective);
	}

	[Theory]
	[InlineData(false, ThrottleVerdict.Clear)]
	[InlineData(true, ThrottleVerdict.Fired)]
	public void HrvFallingShouldNotFireWhenTheDropDoesNotExceedTheThreshold(bool dip, ThrottleVerdict expected)
	{
		// Arrange: with a zero SD multiplier the drop threshold is 0, so a flat series drops exactly 0 and does not fire.
		double?[] flat6 = [60, 60, 60, 60, 60, 60];
		var days = Series(Today, hrv: dip ? [50, 50, 50, 50, 50, 40] : flat6, sleep: Flat, readiness: Flat);

		// Act
		var day = Evaluate(days, Settings(hrvFallingSdMultiplier: 0));

		// Assert
		day.HrvFalling.DropThreshold.ShouldBe(0);
		day.HrvFalling.Verdict.ShouldBe(expected);
	}

	[Theory]
	[InlineData(50, ThrottleVerdict.Clear)]
	[InlineData(49, ThrottleVerdict.Fired)]
	public void HrvFallingShouldNotFireWhenLastNightSitsExactlyOnTheFloor(double lastNight, ThrottleVerdict expected)
	{
		// Arrange: the baseline rests on 40s and 60s with a zero SD multiple, so the floor is exactly 50; the drop
		// condition holds in both rows and only last night vs the floor decides.
		var days = Series(Today, hrv: [40, 60, 40, 60, 40, 60, 60, 60, 60, 60, 60, lastNight], sleep: Flat, readiness: Flat);

		// Act
		var day = Evaluate(days, Settings(baselineDays: 6, baselineGapDays: 6, minimumBaselineDays: 6, hrvSdMultiplier: 0, hrvFallingSdMultiplier: 0));

		// Assert
		day.Hrv.Threshold.ShouldBe(50);
		day.HrvFalling.DropThreshold.ShouldBe(0);
		day.HrvFalling.PreviousValue.ShouldBe(60);
		day.HrvFalling.LastNightMs.ShouldBe(lastNight);
		day.HrvFalling.Verdict.ShouldBe(expected);
	}

	[Fact]
	public void HrvFallingShouldNotFireWhenTheDropIsLargeButLastNightStaysAboveTheFloor()
	{
		// Arrange: the 7-day average falls by more than half the baseline SD, but last night's 45 stays above the floor.
		double?[] hrv = [.. Enumerable.Repeat<double?>(60, 6), 40, 60, 40, 60, 40, 60, 40, 60, .. Enumerable.Repeat<double?>(60, 5), .. Enumerable.Repeat<double?>(50, 6), 45];
		var days = Series(Today, hrv: hrv, sleep: Flat, readiness: Flat);

		// Act
		var day = Evaluate(days, Settings(baselineDays: 20, minimumBaselineDays: 20, hrvAverageDays: 7, hrvFallingDays: 5));

		// Assert
		day.HrvFalling.DropThreshold!.Value.ShouldBeLessThan(day.HrvFalling.PreviousValue!.Value - day.Hrv.Value!.Value);
		day.HrvFalling.LastNightMs!.Value.ShouldBeGreaterThanOrEqualTo(day.Hrv.Threshold!.Value);
		day.HrvFalling.Verdict.ShouldBe(ThrottleVerdict.Clear);
	}

	[Fact]
	public void HrvFallingShouldNotFireWhenTheDropIsExactlyTheThresholdAndLastNightIsUnderTheFloor()
	{
		// Arrange: zero multipliers make the drop threshold and the floor exact (0 and 50); the drop is exactly 0,
		// so only a `>` comparison keeps the rule clear although last night sits under the floor.
		var days = Series(Today, hrv: [40, 60, 40, 60, 40, 60, 60, 60, 60, 60, 80, 40], sleep: Flat, readiness: Flat);

		// Act
		var day = Evaluate(days, Settings(baselineDays: 6, baselineGapDays: 6, minimumBaselineDays: 6, hrvAverageDays: 2, hrvFallingDays: 5, hrvSdMultiplier: 0, hrvFallingSdMultiplier: 0));

		// Assert
		day.HrvFalling.DropThreshold.ShouldBe(0);
		day.HrvFalling.PreviousValue.ShouldBe(60);
		Near(day.Hrv.Value, 60.0);
		day.HrvFalling.LastNightMs.ShouldBe(40);
		day.Hrv.Threshold.ShouldBe(50);
		day.HrvFalling.Verdict.ShouldBe(ThrottleVerdict.Clear);
	}

	[Fact]
	public void HrvFallingShouldNotFireWhenTheDropStaysUnderTheThresholdEvenUnderTheFloor()
	{
		// Arrange: last night sits under the floor, but the 7-day average fell by only 3 ms, under half the 10.95 SD.
		var days = Series(Today, hrv: [40, 60, 40, 60, 40, 60, 60, 76, 76, 76, 76, 38], sleep: Flat, readiness: Flat);

		// Act
		var day = Evaluate(days, Settings(baselineDays: 6, baselineGapDays: 6, minimumBaselineDays: 6, hrvAverageDays: 2, hrvFallingDays: 5));

		// Assert
		day.HrvFalling.DropThreshold!.Value.ShouldBeGreaterThan(day.HrvFalling.PreviousValue!.Value - day.Hrv.Value!.Value);
		day.HrvFalling.LastNightMs!.Value.ShouldBeLessThan(day.Hrv.Threshold!.Value);
		day.HrvFalling.Verdict.ShouldBe(ThrottleVerdict.Clear);
	}

	[Fact]
	public void HrvFallingShouldBeNoDataWhenBaselinePreviousAverageOrLastNightIsMissing()
	{
		// Arrange: three arrangements, each missing one of the rule's inputs.
		var noBaseline = Evaluate(Series(Today, hrv: [50, 50, 40], sleep: Flat, readiness: Flat), Settings());
		var noPrevious = Evaluate(Series(Today, hrv: [50, 50, 50, 50, 50, 50, 40], sleep: Flat, readiness: Flat), Settings(baselineDays: 5, minimumBaselineDays: 5, hrvAverageDays: 1, hrvFallingDays: 7));
		var noLastNight = Evaluate(Series(Today, hrv: [50, 50, 50, 50, 50, 50, null], sleep: Flat, readiness: Flat), Settings(baselineDays: 5, minimumBaselineDays: 4, hrvAverageDays: 2, hrvFallingDays: 5));

		// Assert
		noBaseline.HrvFalling.Verdict.ShouldBe(ThrottleVerdict.NoData);
		noBaseline.HrvFalling.PreviousValue.ShouldBeNull();
		noBaseline.HrvFalling.DropThreshold.ShouldBeNull();
		noBaseline.HrvFalling.LastNightMs.ShouldBe(40);
		noPrevious.HrvFalling.Verdict.ShouldBe(ThrottleVerdict.NoData);
		noPrevious.HrvFalling.PreviousValue.ShouldBeNull();
		noPrevious.HrvFalling.DropThreshold.ShouldNotBeNull();
		noPrevious.HrvFalling.LastNightMs.ShouldBe(40);
		noLastNight.HrvFalling.Verdict.ShouldBe(ThrottleVerdict.NoData);
		noLastNight.HrvFalling.PreviousValue.ShouldBe(50);
		noLastNight.HrvFalling.DropThreshold.ShouldBe(0);
		noLastNight.HrvFalling.LastNightMs.ShouldBeNull();
	}

	[Fact]
	public void HrvFallingAndShortSleepShouldShareOneHoldIntervalsDirective()
	{
		// Arrange
		double?[] steady = [.. Enumerable.Repeat<double?>(60, 26)];
		double?[] hrv = [.. Enumerable.Repeat<double?>(60, 6), 40, 60, 40, 60, 40, 60, 40, 60, .. Enumerable.Repeat<double?>(60, 5), .. Enumerable.Repeat<double?>(58, 6), 20];
		var days = Series(Today, hrv: hrv, sleep: steady, readiness: steady, sleepS: [25200, 15000]);

		// Act
		var day = Evaluate(days, Settings(baselineDays: 20, minimumBaselineDays: 20, hrvAverageDays: 7, hrvFallingDays: 5));

		// Assert: short sleep comes first, then HRV falling, in one clause list.
		day.ShortSleep.Verdict.ShouldBe(ThrottleVerdict.Fired);
		day.HrvFalling.Verdict.ShouldBe(ThrottleVerdict.Fired);
		day.Condition.ShouldBe(ThrottleCondition.Green);
		day.Directive.ShouldBe(GreenBothDirective);

		// The optional interval floor joins the same directive when the average sits under it.
		var withFloor = Evaluate(days, Settings(baselineDays: 20, minimumBaselineDays: 20, hrvAverageDays: 7, hrvFallingDays: 5, hrvIntervalsFloorMs: 60));
		withFloor.Directive.ShouldBe(GreenAllDirective);
	}

	[Fact]
	public void HrvFallingOnARedDayShouldKeepRedAndRedDirective()
	{
		// Arrange
		var days = Series(Today, hrv: [50, 50, 50, 50, 50, 10], sleep: Flat, readiness: Flat);

		// Act
		var day = Evaluate(days, Settings());

		// Assert
		day.HrvFalling.Verdict.ShouldBe(ThrottleVerdict.Fired);
		day.Condition.ShouldBe(ThrottleCondition.Red);
		day.Directive.ShouldBe(RedDirective);
	}

	[Fact]
	public void HrvFallingShouldNeverCountTowardMinimumSignals()
	{
		// Arrange: only HRV has data; the falling rule fires although the one evaluable signal stays below the two needed.
		var days = Series(Today, hrv: [40, 60, 40, 60, 40, 60, 60, 60, 60, 60, 45, 38]);

		// Act
		var day = Evaluate(days, Settings(baselineDays: 6, baselineGapDays: 6, minimumBaselineDays: 6, hrvAverageDays: 2, hrvFallingDays: 5));

		// Assert
		day.HrvFalling.Verdict.ShouldBe(ThrottleVerdict.Fired);
		day.Hrv.Verdict.ShouldBe(ThrottleVerdict.Clear);
		day.Condition.ShouldBe(ThrottleCondition.Unknown);
		day.Directive.ShouldBeNull();
	}

	[Theory]
	[InlineData(null)]
	[InlineData(54.0)]
	[InlineData(54.1)]
	public void HrvIntervalsFloorMsShouldHoldIntervalsOnlyStrictlyBelowTheFloor(double? floor)
	{
		// Arrange: the 7-day average is exactly 54 and the falling rule stays clear, so only the floor can hold intervals.
		double?[] hrv = [.. Enumerable.Repeat<double?>(50, 7), .. Enumerable.Repeat<double?>(60, 6), 18];
		double?[] steady = [.. Enumerable.Repeat<double?>(60, 14)];
		var days = Series(Today, hrv: hrv, sleep: steady, readiness: steady);

		// Act
		var day = Evaluate(days, Settings(baselineDays: 14, minimumBaselineDays: 14, hrvAverageDays: 7, hrvFallingDays: 5, hrvIntervalsFloorMs: floor));

		// Assert
		Near(day.Hrv.Value, 54.0);
		day.Hrv.Verdict.ShouldBe(ThrottleVerdict.Clear);
		day.HrvFalling.Verdict.ShouldBe(ThrottleVerdict.Clear);
		day.Condition.ShouldBe(ThrottleCondition.Green);
		day.Directive.ShouldBe(floor is 54.1 ? GreenFloorDirective : GreenDirective);
	}

	[Fact]
	public void ABaselineShouldLeaveOutDaysCarryingAnExcludedTag()
	{
		// Arrange: the five flu nights D-40..D-36 sit inside the baseline D-87..D-28 and carry illness, which the settings exclude.
		var settings = new ThrottleSettings { BaselineExcludedTags = [DayTag.Illness] };

		// Act
		var day = Evaluate(FluSeries(), settings, Tagged(DayTag.Illness, 36, 37, 38, 39, 40));

		// Assert: the flu no longer widens the spread, so the 7-night dip of 60 fires.
		Near(day.Hrv.Value, 60.0);
		Near(day.Hrv.Baseline, 3574.0 / 55.0);
		Near(day.Hrv.Threshold, (3574.0 / 55.0) - Math.Sqrt(18644.0 / 55.0 / 54.0));
		day.Hrv.BaselineCount.ShouldBe(55);
		day.Hrv.Verdict.ShouldBe(ThrottleVerdict.Fired);
		day.Sleep.BaselineCount.ShouldBe(55);
		day.Readiness.BaselineCount.ShouldBe(55);
		day.Condition.ShouldBe(ThrottleCondition.Red);
	}

	[Fact]
	public void ABaselineShouldKeepTaggedDaysWhoseTagIsNotExcluded()
	{
		// Arrange: the flu nights carry illness; the baseline excludes nothing, or travel, never illness.
		ThrottleSettings[] settings = [new ThrottleSettings(), new ThrottleSettings { BaselineExcludedTags = [DayTag.Travel] }];

		// Act
		var days = settings.Select(s => Evaluate(FluSeries(), s, Tagged(DayTag.Illness, 36, 37, 38, 39, 40))).ToList();

		// Assert: the flu stays in the baseline and hides the dip, as today's rule reads it.
		foreach (var day in days)
		{
			Near(day.Hrv.Baseline, 3774.0 / 60.0);
			Near(day.Hrv.Threshold, (3774.0 / 60.0) - Math.Sqrt(15997.0 / 5.0 / 59.0));
			day.Hrv.BaselineCount.ShouldBe(60);
			day.Hrv.Verdict.ShouldBe(ThrottleVerdict.Clear);
			day.Condition.ShouldBe(ThrottleCondition.Green);
		}
	}

	[Fact]
	public void TaggedDaysShouldStillCountInTheAverageWindows()
	{
		// Arrange: illness is excluded and the seven value nights carry it; the flu nights do not.
		var settings = new ThrottleSettings { BaselineExcludedTags = [DayTag.Illness] };

		// Act
		var day = Evaluate(FluSeries(), settings, Tagged(DayTag.Illness, 0, 1, 2, 3, 4, 5, 6));

		// Assert: the exclusions touch the baseline windows only, so the tagged nights still average.
		Near(day.Hrv.Value, 60.0);
		day.Hrv.BaselineCount.ShouldBe(60);
		Near(day.Hrv.Baseline, 3774.0 / 60.0);
		Near(day.Sleep.Value, 60.0);
		day.Hrv.Verdict.ShouldBe(ThrottleVerdict.Clear);
		day.Condition.ShouldBe(ThrottleCondition.Green);
	}

	[Fact]
	public void ExcludedDaysShouldCountAgainstTheMinimumBaselineDays()
	{
		// Arrange: five sleep days fill the 5-day baseline; one of them carries the excluded tag.
		var days = Series(Today, sleep: [1, 2, 3, 4, 5]);

		// Act
		var day = Evaluate(days, Settings(baselineExcludedTags: [DayTag.Illness]), Tagged(DayTag.Illness, 2));

		// Assert: the excluded day drops the baseline below its minimum, so there is no floor.
		day.Sleep.BaselineCount.ShouldBe(4);
		day.Sleep.Threshold.ShouldBeNull();
		day.Sleep.Verdict.ShouldBe(ThrottleVerdict.NoData);
		Near(day.Sleep.Value, 5.0);
	}

	[Fact]
	public void AThreeWeekHrvTroughShouldStayRedWhileTheBaselineLeavesOutTheTrough()
	{
		// Arrange: 60 normal nights cycling 61 66 69 63 67 64 65, then 21 trough nights (7 each at 48, 50, 53); the judged day is trough day 21.
		double?[] cycle = [61, 66, 69, 63, 67, 64, 65];
		double?[] hrv = [.. Enumerable.Range(0, 60).Select(i => cycle[i % 7]), .. Enumerable.Repeat<double?>(48, 7), .. Enumerable.Repeat<double?>(50, 7), .. Enumerable.Repeat<double?>(53, 7)];
		var days = Series(Today, hrv: hrv, sleep: [.. Enumerable.Repeat<double?>(60, 81)], readiness: [.. Enumerable.Repeat<double?>(60, 81)]);

		// Act
		var day = Evaluate(days, new ThrottleSettings());

		// Assert: the baseline (D-87..D-28) holds only normal days, so 12 ms below the earlier normal still fires.
		Near(day.Hrv.Value, 53.0);
		Near(day.Hrv.Baseline, 3444.0 / 53.0);
		Near(day.Hrv.Threshold, (3444.0 / 53.0) - Math.Sqrt(17542.0 / 53.0 / 52.0));
		day.Hrv.BaselineCount.ShouldBe(53);
		day.Hrv.Verdict.ShouldBe(ThrottleVerdict.Fired);
		day.Condition.ShouldBe(ThrottleCondition.Red);
	}

	[Fact]
	public void ASleepTroughShouldStayBelowTheFloorWhileTheBaselineLeavesOutTheTrough()
	{
		// Arrange: 60 nights at 70, then 21 at 40; HRV and readiness stay flat at 60, so only the sleep floor decides.
		var days = Series(Today, hrv: [.. Enumerable.Repeat<double?>(60, 81)], sleep: [.. Enumerable.Repeat<double?>(70, 60), .. Enumerable.Repeat<double?>(40, 21)], readiness: [.. Enumerable.Repeat<double?>(60, 81)]);

		// Act
		var day = Evaluate(days, new ThrottleSettings());

		// Assert: the floor (D-87..D-28) rests on the 70s, so the trough stays below it.
		Near(day.Sleep.Threshold, 70.0);
		day.Sleep.BaselineCount.ShouldBe(53);
		Near(day.Sleep.Value, 40.0);
		day.Sleep.Verdict.ShouldBe(ThrottleVerdict.Fired);
	}

	[Fact]
	public void DeloadWeekShouldReplaceTheGreenStrengthGuidance()
	{
		// Arrange
		var days = Series(Today, hrv: Flat, sleep: Flat, readiness: Flat);

		// Act
		var day = Evaluate(days, Settings(), calendar: DeloadCalendar(Today.AddDays(3)));

		// Assert
		day.Condition.ShouldBe(ThrottleCondition.Green);
		day.Directive.ShouldBe(GreenDeloadDirective);
		day.TrainingCalendar.ShouldNotBeNull();
		(day.TrainingCalendar.BlockName, day.TrainingCalendar.WeekNumber, day.TrainingCalendar.WeekType, day.TrainingCalendar.DaysUntilRetest).ShouldBe(("Base block", 4, TrainingWeekType.Deload, 3));
	}

	[Fact]
	public void DeloadWeekShouldKeepTheHoldReasonsAlongsideTheDeloadGuidance()
	{
		// Arrange
		var days = Series(Today, hrv: Flat, sleep: Flat, readiness: Flat, sleepS: [25200, 16200]);

		// Act
		var day = Evaluate(days, Settings(), calendar: DeloadCalendar());

		// Assert
		day.Condition.ShouldBe(ThrottleCondition.Green);
		day.Directive.ShouldBe(GreenShortSleepDeloadDirective);
		day.ShortSleep.Verdict.ShouldBe(ThrottleVerdict.Fired);
	}

	[Fact]
	public void DeloadWeekShouldSoftenTheRedDirective()
	{
		// Arrange
		var days = Series(Today, hrv: Dip, sleep: Flat, readiness: Flat);

		// Act
		var day = Evaluate(days, Settings(), calendar: DeloadCalendar());

		// Assert
		day.Condition.ShouldBe(ThrottleCondition.Red);
		day.Directive.ShouldBe(RedDeloadDirective);
	}

	[Fact]
	public void NonDeloadWeekShouldKeepTheDirectivesVerbatimAndCarryTheCalendar()
	{
		// Arrange
		var days = Series(Today, hrv: Flat, sleep: Flat, readiness: Flat);

		// Act
		var day = Evaluate(days, Settings(), calendar: BuildCalendar());

		// Assert
		day.Directive.ShouldBe(GreenDirective);
		day.TrainingCalendar.ShouldNotBeNull();
		(day.TrainingCalendar.WeekNumber, day.TrainingCalendar.WeekType).ShouldBe((1, TrainingWeekType.Build));
	}

	[Fact]
	public void DayOutsideEveryBlockShouldKeepTheDirectivesAndCarryNoCalendar()
	{
		// Arrange
		var days = Series(Today, hrv: Flat, sleep: Flat, readiness: Flat);
		var future = new TrainingCalendarSettings { Blocks = [new TrainingBlockSetting { Name = "Later", StartDate = Today.AddDays(30), EndDate = Today.AddDays(60) }] };

		// Act
		var day = Evaluate(days, Settings(), calendar: future);

		// Assert
		day.Directive.ShouldBe(GreenDirective);
		day.TrainingCalendar.ShouldBeNull();
	}

	[Fact]
	public void UnknownDayShouldStayNullOnADeloadWeekButCarryTheCalendar()
	{
		// Act
		var day = Evaluate([], Settings(), calendar: DeloadCalendar());

		// Assert
		day.Condition.ShouldBe(ThrottleCondition.Unknown);
		day.Directive.ShouldBeNull();
		day.TrainingCalendar.ShouldNotBeNull();
		day.TrainingCalendar.WeekType.ShouldBe(TrainingWeekType.Deload);
	}

	private static void Near(double? actual, double expected)
	{
		actual.ShouldNotBeNull();
		actual.Value.ShouldBe(expected, 1e-9);
	}

	private static ThrottleDayDto Evaluate(IEnumerable<ThrottleDay> days, ThrottleSettings settings, IEnumerable<DayTagsDto>? dayTags = null, TrainingCalendarSettings? calendar = null) =>
		new ReadinessThrottle(settings, calendar).Evaluate(days, dayTags ?? [], Today, Today).Single();

	/// <summary>A block whose week 4 (the default wave's deload week) is <see cref="Today"/>.</summary>
	private static TrainingCalendarSettings DeloadCalendar(DateOnly? retest = null) => new()
	{
		Blocks = [new TrainingBlockSetting { Name = "Base block", StartDate = Today.AddDays(-21), EndDate = Today.AddDays(13), RetestDate = retest }],
	};

	/// <summary>A block that starts on <see cref="Today"/>, so today is week 1 (a build week).</summary>
	private static TrainingCalendarSettings BuildCalendar() => new()
	{
		Blocks = [new TrainingBlockSetting { Name = "Base block", StartDate = Today, EndDate = Today.AddDays(55) }],
	};

	private static ThrottleSettings Settings(
		int baselineDays = 5,
		int baselineGapDays = 0,
		int minimumBaselineDays = 5,
		int hrvAverageDays = 1,
		double hrvSdMultiplier = 1,
		int sleepAverageDays = 1,
		int readinessAverageDays = 1,
		int minimumSignals = 2,
		double shortSleepHours = 5.0,
		int shortSleepNights = 2,
		int hrvFallingDays = 5,
		double hrvFallingSdMultiplier = 0.5,
		double? hrvIntervalsFloorMs = null,
		IReadOnlyList<DayTag>? baselineExcludedTags = null) => new()
		{
			MinimumSignals = minimumSignals,
			BaselineDays = baselineDays,
			BaselineGapDays = baselineGapDays,
			MinimumBaselineDays = minimumBaselineDays,
			HrvAverageDays = hrvAverageDays,
			HrvSdMultiplier = hrvSdMultiplier,
			SleepAverageDays = sleepAverageDays,
			ReadinessAverageDays = readinessAverageDays,
			ShortSleepHours = shortSleepHours,
			ShortSleepNights = shortSleepNights,
			HrvFallingDays = hrvFallingDays,
			HrvFallingSdMultiplier = hrvFallingSdMultiplier,
			HrvIntervalsFloorMs = hrvIntervalsFloorMs,
			BaselineExcludedTags = baselineExcludedTags ?? [],
		};

	private static List<DayTagsDto> Tagged(DayTag tag, params int[] daysBack) => [.. daysBack.Select(back => new DayTagsDto { Date = Today.AddDays(-back), Tags = [tag] })];

	/// <summary>88 nights ending on Today: HRV cycles by index, 40 on the flu nights D-40..D-36, 60 on the last 7; sleep and readiness flat 60.</summary>
	private static List<ThrottleDay> FluSeries()
	{
		double?[] cycle = [61, 66, 69, 63, 67, 64, 65];
		double?[] hrv = [.. Enumerable.Range(0, 88).Select(i => i is >= 47 and <= 51 ? 40.0 : i >= 81 ? 60.0 : cycle[i % 7])];
		return Series(Today, hrv: hrv, sleep: [.. Enumerable.Repeat<double?>(60, 88)], readiness: [.. Enumerable.Repeat<double?>(60, 88)]);
	}

	/// <summary>Builds consecutive days ending on <paramref name="end"/>; every array is aligned to the end and may be shorter or null.</summary>
	private static List<ThrottleDay> Series(DateOnly end, double?[]? hrv = null, string?[]? status = null, double?[]? sleep = null, double?[]? readiness = null, int?[]? sleepS = null)
	{
		var length = new[] { hrv?.Length ?? 0, status?.Length ?? 0, sleep?.Length ?? 0, readiness?.Length ?? 0, sleepS?.Length ?? 0 }.Max();
		var days = new List<ThrottleDay>();
		for (var i = 0; i < length; i++)
		{
			var fromEnd = length - 1 - i;
			days.Add(new ThrottleDay(end.AddDays(-fromEnd), At(hrv, fromEnd), AtStatus(status, fromEnd), At(sleep, fromEnd), At(readiness, fromEnd), AtInt(sleepS, fromEnd)));
		}

		return days;
	}

	private static double? At(double?[]? values, int fromEnd) => values is not null && fromEnd < values.Length ? values[values.Length - 1 - fromEnd] : null;

	private static int? AtInt(int?[]? values, int fromEnd) => values is not null && fromEnd < values.Length ? values[values.Length - 1 - fromEnd] : null;

	private static string? AtStatus(string?[]? values, int fromEnd) => values is not null && fromEnd < values.Length ? values[values.Length - 1 - fromEnd] : null;
}
