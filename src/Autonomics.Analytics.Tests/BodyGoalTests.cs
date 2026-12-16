using Autonomics.Models;

using Shouldly;

using Xunit;

namespace Autonomics.Analytics.Tests;

public sealed class BodyGoalTests
{
	private static readonly DateOnly Date = new(2026, 11, 30);
	private static readonly DateTime Start = new(2026, 11, 2, 7, 0, 0, DateTimeKind.Unspecified);

	private static readonly decimal[] Weights = [80.0m, 79.5m, 79.0m, 78.5m, 78.0m];
	private static readonly decimal[] FatFree = [64.0m, 63.7m, 63.4m, 63.1m, 62.8m];

	[Fact]
	public void EvaluateShouldReportACutEatingLeanMass()
	{
		// Arrange
		var readings = Readings(Weights, FatFree);

		// Act
		var goal = BodyGoal.Evaluate(Date, readings, new TargetSettings { WeightMinKg = 70.0, WeightMaxKg = 72.0, LeanMassFloorKg = 58.0 });

		// Assert
		goal.LastReadingDate.ShouldBe(new DateOnly(2026, 11, 30));
		goal.WindowDays.ShouldBe(28);
		goal.WeightTrendKg.ShouldBe(78.91m);
		goal.WeightRateKgPerWeek.ShouldBe(-0.50m);
		goal.BandPosition.ShouldBe(WeightBandPosition.Above);
		goal.BandDistanceKg.ShouldBe(6.91m);
		goal.BandEta.ShouldBe(new DateOnly(2027, 3, 7));
		goal.FatFreeTrendKg.ShouldBe(63.34m);
		goal.FatFreeRateKgPerWeek.ShouldBe(-0.30m);
		goal.FloorMarginKg.ShouldBe(5.34m);
		goal.LeanShare.ShouldBe(0.60m);
		goal.LeanStatus.ShouldBe(LeanMassStatus.LosingLean);
		goal.Targets.WeightMaxKg.ShouldBe(72.0);
	}

	[Fact]
	public void EvaluateShouldPreferNearFloorOverLosingLean()
	{
		// Arrange
		var readings = Readings(Weights, FatFree);

		// Act
		var goal = BodyGoal.Evaluate(Date, readings, new TargetSettings { WeightMinKg = 70.0, WeightMaxKg = 72.0, LeanMassFloorKg = 62.0 });

		// Assert
		goal.FloorMarginKg.ShouldBe(1.34m);
		goal.LeanStatus.ShouldBe(LeanMassStatus.NearFloor);
	}

	[Fact]
	public void EvaluateShouldReportBelowFloor()
	{
		// Arrange
		var readings = Readings(Weights, FatFree);

		// Act
		var goal = BodyGoal.Evaluate(Date, readings, new TargetSettings { WeightMinKg = 70.0, WeightMaxKg = 72.0, LeanMassFloorKg = 63.50 });

		// Assert
		goal.FloorMarginKg.ShouldBe(-0.16m);
		goal.LeanStatus.ShouldBe(LeanMassStatus.BelowFloor);
	}

	[Fact]
	public void EvaluateShouldReportOkWhenTheLossIsMostlyFat()
	{
		// Arrange
		var readings = Readings(Weights, [64.0m, 63.9m, 63.8m, 63.7m, 63.6m]);

		// Act
		var goal = BodyGoal.Evaluate(Date, readings, new TargetSettings { WeightMinKg = 70.0, WeightMaxKg = 72.0, LeanMassFloorKg = 58.0 });

		// Assert
		goal.FatFreeTrendKg.ShouldBe(63.78m);
		goal.FatFreeRateKgPerWeek.ShouldBe(-0.10m);
		goal.LeanShare.ShouldBe(0.20m);
		goal.FloorMarginKg.ShouldBe(5.78m);
		goal.LeanStatus.ShouldBe(LeanMassStatus.Ok);
	}

	[Fact]
	public void EvaluateShouldPlaceTheTrendInsideTheBand()
	{
		// Arrange
		var readings = Readings(Weights, FatFree);

		// Act
		var goal = BodyGoal.Evaluate(Date, readings, new TargetSettings { WeightMinKg = 78.0, WeightMaxKg = 80.0, LeanMassFloorKg = 58.0 });

		// Assert
		goal.BandPosition.ShouldBe(WeightBandPosition.InBand);
		goal.BandDistanceKg.ShouldBe(0m);
		goal.BandEta.ShouldBeNull();
	}

	[Fact]
	public void EvaluateShouldGiveNoEtaWhenMovingAwayFromTheBand()
	{
		// Arrange
		var readings = Readings(Weights, FatFree);

		// Act
		var goal = BodyGoal.Evaluate(Date, readings, new TargetSettings { WeightMinKg = 79.0, WeightMaxKg = 80.0, LeanMassFloorKg = 58.0 });

		// Assert
		goal.BandPosition.ShouldBe(WeightBandPosition.Below);
		goal.BandDistanceKg.ShouldBe(0.09m);
		goal.BandEta.ShouldBeNull();
	}

	[Fact]
	public void EvaluateShouldProjectTheEtaFromTheUnroundedDistanceKg()
	{
		// Arrange: the trend is 78.91 and the max 71.983, so the distance is 6.927; rounded to 6.93 the ETA is a day later
		var readings = Readings(Weights, FatFree);

		// Act
		var goal = BodyGoal.Evaluate(Date, readings, new TargetSettings { WeightMaxKg = 71.983, LeanMassFloorKg = 58.0 });

		// Assert
		goal.BandPosition.ShouldBe(WeightBandPosition.Above);
		goal.BandDistanceKg.ShouldBe(6.93m);
		goal.BandEta.ShouldBe(new DateOnly(2027, 3, 7));
	}

	[Fact]
	public void EvaluateShouldGiveAnEtaWhenBelowAndRising()
	{
		// passes-at-base: the below-and-rising ETA branch already computes the right date
		// Arrange: rising weight under the minimum
		var readings = Readings([70.0m, 70.5m, 71.0m, 71.5m, 72.0m], FatFree);

		// Act
		var goal = BodyGoal.Evaluate(Date, readings, new TargetSettings { WeightMinKg = 72.0, LeanMassFloorKg = 58.0 });

		// Assert
		goal.BandPosition.ShouldBe(WeightBandPosition.Below);
		goal.BandDistanceKg.ShouldBe(0.91m);
		goal.BandEta.ShouldBe(new DateOnly(2026, 12, 13));
	}

	[Fact]
	public void EvaluateShouldProjectTheBelowEtaFromTheUnroundedDistanceKg()
	{
		// Arrange: the trend is 71.09 and the min 72.017, so the distance is 0.927; rounded to 0.93 the ETA is a day later
		var readings = Readings([70.0m, 70.5m, 71.0m, 71.5m, 72.0m], FatFree);

		// Act
		var goal = BodyGoal.Evaluate(Date, readings, new TargetSettings { WeightMinKg = 72.017, LeanMassFloorKg = 58.0 });

		// Assert
		goal.BandPosition.ShouldBe(WeightBandPosition.Below);
		goal.BandDistanceKg.ShouldBe(0.93m);
		goal.BandEta.ShouldBe(new DateOnly(2026, 12, 13));
	}

	[Fact]
	public void EvaluateShouldUseOnlyTheMaximumWhenTheMinimumIsUnset()
	{
		// Arrange
		var readings = Readings(Weights, FatFree);

		// Act
		var goal = BodyGoal.Evaluate(Date, readings, new TargetSettings { WeightMaxKg = 72.0, LeanMassFloorKg = 58.0 });

		// Assert
		goal.BandPosition.ShouldBe(WeightBandPosition.Above);
		goal.BandDistanceKg.ShouldBe(6.91m);
	}

	[Fact]
	public void EvaluateShouldUseOnlyTheMinimumWhenTheMaximumIsUnset()
	{
		// passes-at-base: the min-only band already lands inBand
		// Arrange
		var readings = Readings(Weights, FatFree);

		// Act
		var goal = BodyGoal.Evaluate(Date, readings, new TargetSettings { WeightMinKg = 70.0, LeanMassFloorKg = 58.0 });

		// Assert
		goal.BandPosition.ShouldBe(WeightBandPosition.InBand);
		goal.BandDistanceKg.ShouldBe(0m);
		goal.BandEta.ShouldBeNull();
	}

	[Fact]
	public void EvaluateShouldIgnoreReadingsAfterTheDate()
	{
		// Arrange
		var readings = Readings(Weights, FatFree);

		// Act
		var goal = BodyGoal.Evaluate(new DateOnly(2026, 11, 23), readings, new TargetSettings { WeightMinKg = 70.0, WeightMaxKg = 72.0, LeanMassFloorKg = 58.0 });

		// Assert
		goal.LastReadingDate.ShouldBe(new DateOnly(2026, 11, 23));
		goal.WeightTrendKg.ShouldBe(79.28m);
		goal.WeightRateKgPerWeek.ShouldBe(-0.50m);
	}

	[Fact]
	public void EvaluateShouldIgnoreReadingsOutsideTheWindow()
	{
		// Arrange
		var readings = Readings(Weights, FatFree);
		var old = new BodyGoalReading { MeasuredLocal = new DateTime(2026, 10, 5, 7, 0, 0, DateTimeKind.Unspecified), WeightKg = 90.0m };

		// Act
		var goal = BodyGoal.Evaluate(Date, [.. readings, old], new TargetSettings { WeightMinKg = 70.0, WeightMaxKg = 72.0, LeanMassFloorKg = 58.0 });

		// Assert
		goal.WeightRateKgPerWeek.ShouldBe(-0.50m);
	}

	[Fact]
	public void EvaluateShouldNeedFourReadings()
	{
		// Arrange
		var readings = Readings([79.0m, 78.5m, 78.0m], FatFree, startIndex: 2);

		// Act
		var goal = BodyGoal.Evaluate(Date, readings, new TargetSettings { WeightMinKg = 70.0, WeightMaxKg = 72.0, LeanMassFloorKg = 58.0 });

		// Assert
		goal.WeightRateKgPerWeek.ShouldBeNull();
		goal.FatFreeRateKgPerWeek.ShouldBeNull();
		goal.LeanShare.ShouldBeNull();
	}

	[Fact]
	public void EvaluateShouldNeedFourteenDaysOfSpan()
	{
		// Arrange: four readings inside a 13-day span
		List<BodyGoalReading> readings =
		[
			new() { MeasuredLocal = new DateTime(2026, 11, 17, 7, 0, 0, DateTimeKind.Unspecified), WeightKg = 80.0m, FatFreeKg = 64.0m },
			new() { MeasuredLocal = new DateTime(2026, 11, 21, 7, 0, 0, DateTimeKind.Unspecified), WeightKg = 79.7m, FatFreeKg = 63.8m },
			new() { MeasuredLocal = new DateTime(2026, 11, 26, 7, 0, 0, DateTimeKind.Unspecified), WeightKg = 79.4m, FatFreeKg = 63.6m },
			new() { MeasuredLocal = new DateTime(2026, 11, 30, 7, 0, 0, DateTimeKind.Unspecified), WeightKg = 79.1m, FatFreeKg = 63.4m },
		];

		// Act
		var goal = BodyGoal.Evaluate(Date, readings, new TargetSettings { WeightMinKg = 70.0, WeightMaxKg = 72.0, LeanMassFloorKg = 58.0 });

		// Assert
		goal.WeightRateKgPerWeek.ShouldBeNull();
		goal.FatFreeRateKgPerWeek.ShouldBeNull();
		goal.LeanShare.ShouldBeNull();
	}

	[Fact]
	public void EvaluateShouldBeUnknownWithoutReadings()
	{
		// Act
		var goal = BodyGoal.Evaluate(Date, [], new TargetSettings { WeightMinKg = 70.0, WeightMaxKg = 72.0, LeanMassFloorKg = 58.0 });

		// Assert
		goal.Date.ShouldBe(Date);
		goal.LastReadingDate.ShouldBeNull();
		goal.WindowDays.ShouldBe(28);
		goal.WeightTrendKg.ShouldBeNull();
		goal.BandPosition.ShouldBe(WeightBandPosition.Unknown);
		goal.LeanStatus.ShouldBe(LeanMassStatus.Unknown);
		goal.Targets.WeightMinKg.ShouldBe(70.0);
	}

	[Fact]
	public void EvaluateShouldBeUnknownWithoutFloorOrCut()
	{
		// Arrange
		var readings = Readings([80.0m, 80.0m, 80.0m, 80.0m, 80.0m], FatFree);

		// Act
		var goal = BodyGoal.Evaluate(Date, readings, new TargetSettings());

		// Assert
		goal.LeanShare.ShouldBeNull();
		goal.LeanStatus.ShouldBe(LeanMassStatus.Unknown);
	}

	[Fact]
	public void EvaluateShouldTrendFatFreeAtTheLastReadingThatHasIt()
	{
		// Arrange: the last reading has no fat-free mass
		List<BodyGoalReading> readings =
		[
			new BodyGoalReading { MeasuredLocal = Start, WeightKg = 80.0m, FatFreeKg = 64.0m },
			new BodyGoalReading { MeasuredLocal = Start.AddDays(7), WeightKg = 79.5m, FatFreeKg = 63.7m },
			new BodyGoalReading { MeasuredLocal = Start.AddDays(14), WeightKg = 79.0m, FatFreeKg = 63.4m },
			new BodyGoalReading { MeasuredLocal = Start.AddDays(21), WeightKg = 78.5m, FatFreeKg = 63.1m },
			new BodyGoalReading { MeasuredLocal = Start.AddDays(28), WeightKg = 78.0m },
		];

		// Act
		var goal = BodyGoal.Evaluate(Date, readings, new TargetSettings());

		// Assert
		goal.FatFreeTrendKg.ShouldBe(63.57m);
		goal.FatFreeRateKgPerWeek.ShouldBe(-0.30m);
	}

	[Fact]
	public void EvaluateShouldAnchorTheFatFreeRateAtTheLastWeightReading()
	{
		// Arrange: a fat-free reading 33 days before the last weight reading, outside its 28-day window
		List<BodyGoalReading> readings =
		[
			new BodyGoalReading { MeasuredLocal = new DateTime(2026, 10, 28, 7, 0, 0, DateTimeKind.Unspecified), WeightKg = 85.0m, FatFreeKg = 65.0m },
			new BodyGoalReading { MeasuredLocal = Start, WeightKg = 80.0m, FatFreeKg = 64.0m },
			new BodyGoalReading { MeasuredLocal = Start.AddDays(7), WeightKg = 79.5m, FatFreeKg = 63.7m },
			new BodyGoalReading { MeasuredLocal = Start.AddDays(14), WeightKg = 79.0m, FatFreeKg = 63.4m },
			new BodyGoalReading { MeasuredLocal = Start.AddDays(21), WeightKg = 78.5m, FatFreeKg = 63.1m },
			new BodyGoalReading { MeasuredLocal = Start.AddDays(28), WeightKg = 78.0m },
		];

		// Act
		var goal = BodyGoal.Evaluate(Date, readings, new TargetSettings());

		// Assert
		goal.FatFreeTrendKg.ShouldBe(63.84m);
		goal.FatFreeRateKgPerWeek.ShouldBe(-0.30m);
		goal.WeightRateKgPerWeek.ShouldBe(-0.50m);
	}

	[Fact]
	public void EvaluateShouldGiveAnEtaWithinTheTenYearCap()
	{
		// Arrange: a slope of -0.0155 kg/week projects 3600 days, just inside the cap
		var readings = Readings([80.0m, 79.9845m, 79.9690m, 79.9535m, 79.9380m], FatFree);

		// Act
		var goal = BodyGoal.Evaluate(Date, readings, new TargetSettings { WeightMaxKg = 72.0 });

		// Assert
		goal.BandPosition.ShouldBe(WeightBandPosition.Above);
		goal.BandEta.ShouldBe(new DateOnly(2036, 10, 8));
	}

	[Fact]
	public void EvaluateShouldCapTheEtaAboveTheTenYearCapForASlowerSlope()
	{
		// Arrange: a slope of -0.005 kg/week projects 11186 days, past the cap and far below the old fixture's
		var readings = Readings([80.0m, 79.995m, 79.990m, 79.985m, 79.980m], FatFree);

		// Act
		var goal = BodyGoal.Evaluate(Date, readings, new TargetSettings { WeightMaxKg = 72.0 });

		// Assert
		goal.BandPosition.ShouldBe(WeightBandPosition.Above);
		goal.BandEta.ShouldBeNull();
	}

	[Fact]
	public void EvaluateShouldCapTheEtaAtTenYears()
	{
		// Arrange: a slope of -0.0001 kg/week projects far beyond any DateOnly-safe horizon
		var readings = Readings([80.0m, 79.9999m, 79.9998m, 79.9997m, 79.9996m], FatFree);

		// Act
		var goal = BodyGoal.Evaluate(Date, readings, new TargetSettings { WeightMaxKg = 72.0 });

		// Assert
		goal.BandPosition.ShouldBe(WeightBandPosition.Above);
		goal.BandEta.ShouldBeNull();
	}

	private static List<BodyGoalReading> Readings(decimal[] weights, decimal[] fatFree, int startIndex = 0) =>
		[.. weights.Select((weight, i) => new BodyGoalReading
		{
			MeasuredLocal = Start.AddDays((startIndex + i) * 7),
			WeightKg = weight,
			FatFreeKg = fatFree[startIndex + i],
		})];
}
