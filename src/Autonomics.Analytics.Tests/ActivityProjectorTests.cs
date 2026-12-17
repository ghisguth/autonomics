using Autonomics.Analytics.Projections;
using Autonomics.Models;

using Shouldly;

using Xunit;

namespace Autonomics.Analytics.Tests;

public sealed class ActivityProjectorTests
{
	private const string FullMeta = """
		{"activityName":"Morning","activityType":{"typeKey":"running"},"distance":10000.5,"duration":3600.25,"movingDuration":3500.5,"elevationGain":120.5,
		"averageSpeed":2.75,"activityTrainingLoad":150.25,"aerobicTrainingEffect":3.5,"anaerobicTrainingEffect":1.25,"avgRespirationRate":30.5,
		"averageHR":145.4,"maxHR":171.0,"avgPower":250.0,"fastestSplit_1000":270.26,"fastestSplit_5000":1500.05}
		""";

	private static readonly DateTime Start = new(2026, 3, 1, 7, 30, 15, DateTimeKind.Unspecified);

	[Fact]
	public void ProjectShouldMapEveryMetaFieldWithoutAFitFile()
	{
		// Arrange
		var input = Input(FullMeta);

		// Act
		var row = ActivityProjector.Project(input);

		// Assert
		row.ActivityId.ShouldBe(42);
		row.StartTimeLocal.ShouldBe(Start);
		row.Date.ShouldBe(new DateOnly(2026, 3, 1));
		row.TypeKey.ShouldBe("running");
		row.Name.ShouldBe("Morning");
		row.DistanceM.ShouldBe(10000.5m);
		row.DurationS.ShouldBe(3600.25m);
		row.MovingS.ShouldBe(3500.5m);
		row.ElevationGainM.ShouldBe(120.5m);
		row.AvgSpeedMps.ShouldBe(2.75m);
		row.TrainingLoad.ShouldBe(150.25m);
		row.AerobicTe.ShouldBe(3.5m);
		row.AnaerobicTe.ShouldBe(1.25m);
		row.AvgRespiration.ShouldBe(30.5m);
		row.AvgHrBpm.ShouldBe(145);
		row.MaxHrBpm.ShouldBe(171);
		row.AvgPowerW.ShouldBe(250);
		row.WPerBpm.ShouldBe(1.72m);
		row.Fastest1kS.ShouldBe(270.3m);
		row.Fastest5kS.ShouldBe(1500.1m);
		row.HrSource.ShouldBe("unknown");
		row.ZoneProfileId.ShouldBeNull();
		row.Z1S.ShouldBeNull();
		row.DecouplingPercent.ShouldBeNull();
		row.FitSha256.ShouldBeNull();
		row.FitVersion.ShouldBeNull();
		row.ProjectorVersion.ShouldBe(ActivityProjector.Version);
		row.Sets.ShouldBeEmpty();
	}

	[Fact]
	public void ProjectShouldLeaveAbsentMetaValuesNullAndKeepAZeroDistance()
	{
		// Arrange
		var input = Input("""{"distance":0.0,"duration":"long","averageSpeed":null,"activityType":"running","maxHR":[1]}""");

		// Act
		var row = ActivityProjector.Project(input);

		// Assert
		row.DistanceM.ShouldBe(0m);
		row.DurationS.ShouldBeNull();
		row.MovingS.ShouldBeNull();
		row.AvgSpeedMps.ShouldBeNull();
		row.TypeKey.ShouldBeNull();
		row.Name.ShouldBeNull();
		row.MaxHrBpm.ShouldBeNull();
		row.AvgHrBpm.ShouldBeNull();
		row.WPerBpm.ShouldBeNull();
	}

	[Fact]
	public void ProjectShouldRoundAFractionalHeartRateAwayFromZero()
	{
		// Arrange
		var input = Input("""{"averageHR":145.5}""");

		// Act
		var row = ActivityProjector.Project(input);

		// Assert
		row.AvgHrBpm.ShouldBe(146);
	}

	[Theory]
	[InlineData(250, 125, 2.00)]
	[InlineData(250, 0, null)]
	[InlineData(0, 125, null)]
	public void ProjectShouldDivideMetaPowerByMetaHeartRate(int power, int heartRate, double? expected)
	{
		// Arrange
		var input = Input($$"""{"avgPower":{{power}},"averageHR":{{heartRate}}}""");

		// Act
		var row = ActivityProjector.Project(input);

		// Assert
		row.WPerBpm.ShouldBe(expected is { } value ? (decimal)value : null);
	}

	[Fact]
	public void ProjectShouldTakeRecordDerivedValuesFromTheFitAndSessionValuesFromTheMeta()
	{
		// Arrange
		var fit = Fit() with { AvgHrBpm = 99, AvgPowerW = 111, WPerBpm = 1.12m, Fastest1kS = 268.5m, Fastest5kS = 1490.2m };
		var input = Input(FullMeta, fit);

		// Act
		var row = ActivityProjector.Project(input);

		// Assert
		row.Fastest1kS.ShouldBe(268.5m);
		row.Fastest5kS.ShouldBe(1490.2m);
		row.AvgHrBpm.ShouldBe(145);
		row.AvgPowerW.ShouldBe(250);
		row.WPerBpm.ShouldBe(1.72m);
		row.HrSource.ShouldBe("strap");
		row.ZoneProfileId.ShouldBe(7);
		(new[] { row.Z1S, row.Z2S, row.Z3S, row.Z4S, row.Z5S }).ShouldBe([1, 2, 3, 4, 5]);
		row.DecouplingPercent.ShouldBe(4.5m);
		row.FitSha256.ShouldBe("abc");
		row.FitVersion.ShouldBe(1);
	}

	[Fact]
	public void ProjectShouldFallBackToTheFitForSessionValuesTheMetaLacks()
	{
		// Arrange
		var fit = Fit() with { AvgHrBpm = 99, AvgPowerW = 111, WPerBpm = 1.12m };
		var input = Input("""{"averageHR":0}""", fit);

		// Act
		var row = ActivityProjector.Project(input);

		// Assert
		row.AvgHrBpm.ShouldBe(0);
		row.AvgPowerW.ShouldBe(111);
		row.WPerBpm.ShouldBe(1.12m);
	}

	[Fact]
	public void ProjectShouldFallBackToTheMetaSplitWhenTheFitHasNone()
	{
		// Arrange
		var input = Input(FullMeta, Fit() with { Fastest1kS = null, Fastest5kS = null });

		// Act
		var row = ActivityProjector.Project(input);

		// Assert
		row.Fastest1kS.ShouldBe(270.3m);
		row.Fastest5kS.ShouldBe(1500.1m);
	}

	[Theory]
	[InlineData("LEG_PRESS", "BARBELL_BENCH_PRESS", "Barbell Bench Press")]
	[InlineData(null, "CARDIO", "Cardio")]
	[InlineData("", "CARDIO", "Cardio")]
	[InlineData(null, null, "Unknown")]
	public void ProjectShouldNameTheExerciseFromTheSubCategoryThenTheCategory(string? category, string? subCategory, string expected)
	{
		// Arrange
		var entry = $$"""{{{(category is null ? string.Empty : $"\"category\":\"{category}\"")}}{{(category is not null && subCategory is not null ? "," : string.Empty)}}{{(subCategory is null ? string.Empty : $"\"subCategory\":\"{subCategory}\"")}}}""";
		var input = Input($$"""{"summarizedExerciseSets":[{{entry}}]}""");

		// Act
		var row = ActivityProjector.Project(input);

		// Assert
		var set = row.Sets.ShouldHaveSingleItem();
		set.Exercise.ShouldBe(expected);
		set.Ordinal.ShouldBe(0);
	}

	[Fact]
	public void ProjectShouldKeepTheCategoriesVerbatimAndTheExerciseFromTheSubCategory()
	{
		// Arrange
		var input = Input("""{"summarizedExerciseSets":[{"category":"SQUAT","subCategory":"BELT_SQUAT","sets":3,"reps":36}]}""");

		// Act
		var set = ActivityProjector.Project(input).Sets.ShouldHaveSingleItem();

		// Assert
		set.Category.ShouldBe("SQUAT");
		set.SubCategory.ShouldBe("BELT_SQUAT");
		set.Exercise.ShouldBe("Belt Squat");
		set.Sets.ShouldBe(3);
		set.Reps.ShouldBe(36);
		set.ProjectorVersion.ShouldBe(ActivityProjector.Version);
	}

	[Fact]
	public void ProjectShouldConvertGramsToKilogramsExactly()
	{
		// Arrange
		var input = Input("""{"summarizedExerciseSets":[{"category":"A","maxWeight":62500,"volume":20411.65},{"category":"B","maxWeight":267000,"volume":9612000}]}""");

		// Act
		var sets = ActivityProjector.Project(input).Sets;

		// Assert
		sets[0].MaxWeightKg.ShouldBe(62.5m);
		sets[0].VolumeKg.ShouldBe(20.41165m);
		sets[1].MaxWeightKg.ShouldBe(267m);
		sets[1].VolumeKg.ShouldBe(9612m);
	}

	[Theory]
	[InlineData("0")]
	[InlineData("-1500")]
	[InlineData("\"62500\"")]
	[InlineData("null")]
	public void ProjectShouldTurnANoLoadWeightIntoNull(string weight)
	{
		// Arrange
		var input = Input($$"""{"summarizedExerciseSets":[{"category":"A","maxWeight":{{weight}},"volume":{{weight}}}]}""");

		// Act
		var set = ActivityProjector.Project(input).Sets.ShouldHaveSingleItem();

		// Assert
		set.MaxWeightKg.ShouldBeNull();
		set.VolumeKg.ShouldBeNull();
	}

	[Fact]
	public void ProjectShouldTurnNegativeCountsIntoNullAndKeepZero()
	{
		// Arrange
		var input = Input("""{"summarizedExerciseSets":[{"category":"A","sets":-1,"reps":0}]}""");

		// Act
		var set = ActivityProjector.Project(input).Sets.ShouldHaveSingleItem();

		// Assert
		set.Sets.ShouldBeNull();
		set.Reps.ShouldBe(0);
	}

	[Fact]
	public void ProjectShouldSkipANonObjectEntryAndKeepTheLaterOrdinals()
	{
		// Arrange
		var input = Input("""{"summarizedExerciseSets":[{"category":"A"},5,{"category":"B"}]}""");

		// Act
		var sets = ActivityProjector.Project(input).Sets;

		// Assert
		sets.Select(s => (s.Ordinal, s.Exercise)).ShouldBe([(0, "A"), (2, "B")]);
	}

	[Theory]
	[InlineData("\"x\"")]
	[InlineData("{\"a\":1}")]
	[InlineData("null")]
	public void ProjectShouldIgnoreSummarizedExerciseSetsThatAreNotAnArray(string value)
	{
		// Arrange
		var input = Input($$"""{"summarizedExerciseSets":{{value}}}""");

		// Act
		var row = ActivityProjector.Project(input);

		// Assert
		row.Sets.ShouldBeEmpty();
	}

	[Fact]
	public void ProjectShouldKeepTheSetsOfARunningActivity()
	{
		// Arrange
		var input = Input("""{"activityType":{"typeKey":"running"},"summarizedExerciseSets":[{"category":"UNKNOWN"}]}""");

		// Act
		var row = ActivityProjector.Project(input);

		// Assert
		row.Sets.ShouldHaveSingleItem().Exercise.ShouldBe("Unknown");
	}

	[Fact]
	public void ProjectShouldClassifyARunWithTheGivenRules()
	{
		// Arrange
		var rules = new[] { new RunClassificationRule { Name = "Long", WorkoutType = WorkoutType.LongZ2, MinDistanceM = 10000 } };

		// Act
		var row = ActivityProjector.Project(Input(FullMeta, rules: rules));

		// Assert
		row.WorkoutType.ShouldBe("longZ2");
		row.WorkoutRule.ShouldBe("Long");
	}

	[Fact]
	public void ProjectShouldCallARunNoRuleMatchesOtherWithoutARule()
	{
		// Arrange / Act
		var row = ActivityProjector.Project(Input(FullMeta));

		// Assert
		row.WorkoutType.ShouldBe("other");
		row.WorkoutRule.ShouldBeNull();
	}

	[Theory]
	[InlineData("""{"activityType":{"typeKey":"trail_running","parentTypeId":1}}""")]
	[InlineData("""{"activityType":{"typeKey":"running","parentTypeId":17}}""")]
	[InlineData("""{"activityType":{"typeKey":"virtual_run","parentTypeId":1}}""")]
	public void ProjectShouldTreatEveryRunTypeAsARun(string meta)
	{
		// Arrange / Act
		var row = ActivityProjector.Project(Input(meta));

		// Assert
		row.WorkoutType.ShouldBe("other");
	}

	[Fact]
	public void ProjectShouldGiveATreadmillRunningRunItsOwnTypeWithoutARule()
	{
		// Arrange / Act
		var row = ActivityProjector.Project(Input("""{"activityType":{"typeKey":"treadmill_running","parentTypeId":1}}"""));

		// Assert
		row.WorkoutType.ShouldBe("treadmill");
		row.WorkoutRule.ShouldBeNull();
	}

	[Fact]
	public void ProjectShouldHideDecouplingAndTreadmillTypeForAFitTreadmillSubSport()
	{
		// Arrange: the meta says plain running; the FIT session is a treadmill and carries decoupling and excluded seconds.
		var fit = Fit() with { IsTreadmill = true, CadenceLockExcludedS = 120 };
		var input = Input(FullMeta, fit, rules: new RunClassificationSettings().Rules);

		// Act
		var row = ActivityProjector.Project(input);

		// Assert
		row.WorkoutType.ShouldBe("treadmill");
		row.WorkoutRule.ShouldBeNull();
		row.DecouplingPercent.ShouldBeNull();
		row.CadenceLockExcludedS.ShouldBe(120);
	}

	[Fact]
	public void ProjectShouldCarryTheFitCadenceLockSecondsOnAnOutdoorRun()
	{
		// Arrange
		var input = Input(FullMeta, Fit() with { CadenceLockExcludedS = 45 });

		// Act
		var row = ActivityProjector.Project(input);

		// Assert
		row.CadenceLockExcludedS.ShouldBe(45);
		row.DecouplingPercent.ShouldBe(4.5m);
	}

	[Fact]
	public void ProjectShouldHideTheFitDecouplingOfAMetaOnlyTreadmillRun()
	{
		// Arrange: the type key alone marks the treadmill; the FIT session is a plain run carrying decoupling.
		var input = Input("""{"activityType":{"typeKey":"treadmill_running","parentTypeId":1}}""", Fit());

		// Act
		var row = ActivityProjector.Project(input);

		// Assert
		row.WorkoutType.ShouldBe("treadmill");
		row.DecouplingPercent.ShouldBeNull();
	}

	[Fact]
	public void ProjectShouldHideTheDecouplingWhenARuleClassifiesARunAsATreadmill()
	{
		// Arrange: an outdoor run a user rule types as a treadmill; the hiding keys on the final type, not on the source.
		var rules = new[] { new RunClassificationRule { Name = "Gym", WorkoutType = WorkoutType.Treadmill } };
		var input = Input(FullMeta, Fit(), rules);

		// Act
		var row = ActivityProjector.Project(input);

		// Assert
		row.WorkoutType.ShouldBe("treadmill");
		row.WorkoutRule.ShouldBe("Gym");
		row.DecouplingPercent.ShouldBeNull();
	}

	[Fact]
	public void ProjectShouldKeepATreadmillRunTreadmillEvenWhenAUserRuleMatches()
	{
		// Arrange
		var rules = new RunClassificationSettings().Rules;
		var input = Input("""{"activityType":{"typeKey":"treadmill_running","parentTypeId":1},"activityName":"Threshold"}""", rules: rules);

		// Act
		var row = ActivityProjector.Project(input);

		// Assert
		row.WorkoutType.ShouldBe("treadmill");
		row.WorkoutRule.ShouldBeNull();
	}

	[Theory]
	[InlineData("""{"activityType":{"typeKey":"strength_training","parentTypeId":6},"distance":30000}""")]
	[InlineData("""{"activityType":{"typeKey":"cycling","parentTypeId":2}}""")]
	[InlineData("""{"activityType":"running"}""")]
	[InlineData("{}")]
	public void ProjectShouldGiveNoWorkoutTypeToAnythingButARun(string meta)
	{
		// Arrange
		var rules = new[] { new RunClassificationRule { Name = "Any", WorkoutType = WorkoutType.Sprint } };

		// Act
		var row = ActivityProjector.Project(Input(meta, rules: rules));

		// Assert
		row.WorkoutType.ShouldBeNull();
		row.WorkoutRule.ShouldBeNull();
	}

	[Theory]
	[InlineData("""{"activityType":{"typeKey":"running"},"workoutId":9000000009}""", "Structured")]
	[InlineData("""{"activityType":{"typeKey":"running"},"workoutId":null}""", "Free")]
	[InlineData("""{"activityType":{"typeKey":"running"},"hasIntensityIntervals":true,"splitSummaries":[{"splitType":"INTERVAL_ACTIVE"}]}""", "Free")]
	[InlineData("""{"activityType":{"typeKey":"running"}}""", "Free")]
	public void ProjectShouldTakeAStructuredWorkoutFromTheWorkoutIdOnly(string meta, string expected)
	{
		// Arrange
		var rules = new[]
		{
			new RunClassificationRule { Name = "Structured", WorkoutType = WorkoutType.Intervals, StructuredWorkout = true },
			new RunClassificationRule { Name = "Free", WorkoutType = WorkoutType.BaseRecovery, StructuredWorkout = false },
		};

		// Act
		var row = ActivityProjector.Project(Input(meta, rules: rules));

		// Assert
		row.WorkoutRule.ShouldBe(expected);
	}

	[Fact]
	public void ProjectShouldClassifyWithTheFitZones()
	{
		// Arrange
		var rules = new[] { new RunClassificationRule { Name = "Z5", WorkoutType = WorkoutType.Vo2Max, Zone = 5, MinZoneS = 5 } };

		// Act
		var withFit = ActivityProjector.Project(Input(FullMeta, Fit(), rules));
		var withoutFit = ActivityProjector.Project(Input(FullMeta, rules: rules));

		// Assert
		withFit.WorkoutRule.ShouldBe("Z5");
		withoutFit.WorkoutRule.ShouldBeNull();
	}

	[Fact]
	public void VersionShouldBeFourForTheManualOverrides()
	{
		// Arrange / Act / Assert
		ActivityProjector.Version.ShouldBe(4);
	}

	[Fact]
	public void ProjectShouldLetAManualOverrideWinOverTheRules()
	{
		// Arrange
		var rules = new[] { new RunClassificationRule { Name = "Everything", WorkoutType = WorkoutType.Sprint } };

		// Act
		var row = ActivityProjector.Project(Input(FullMeta, rules: rules, workoutTypeOverride: WorkoutType.Threshold));

		// Assert
		row.WorkoutType.ShouldBe("threshold");
		row.WorkoutRule.ShouldBe(RunClassifier.ManualOverrideRule);
	}

	[Fact]
	public void ProjectShouldLetAManualOverridePullAMetaTreadmillRunOutdoorAndRestoreItsDecoupling()
	{
		// Arrange
		var input = Input("""{"activityType":{"typeKey":"treadmill_running","parentTypeId":1}}""", Fit(), workoutTypeOverride: WorkoutType.LongZ2);

		// Act
		var row = ActivityProjector.Project(input);

		// Assert
		row.WorkoutType.ShouldBe("longZ2");
		row.WorkoutRule.ShouldBe(RunClassifier.ManualOverrideRule);
		row.DecouplingPercent.ShouldBe(4.5m);
	}

	[Fact]
	public void ProjectShouldLetAManualOverridePullAFitTreadmillRunOutdoorAndRestoreItsDecoupling()
	{
		// Arrange: the FIT session alone marks the treadmill (the meta says plain running); an override to an outdoor type still restores the decoupling.
		var fit = Fit() with { IsTreadmill = true };
		var input = Input(FullMeta, fit, rules: new RunClassificationSettings().Rules, workoutTypeOverride: WorkoutType.LongZ2);

		// Act
		var row = ActivityProjector.Project(input);

		// Assert
		row.WorkoutType.ShouldBe("longZ2");
		row.WorkoutRule.ShouldBe(RunClassifier.ManualOverrideRule);
		row.DecouplingPercent.ShouldBe(4.5m);
	}

	[Fact]
	public void ProjectShouldKeepHidingTheDecouplingWhenTheOverrideIsTheTreadmill()
	{
		// Arrange
		var input = Input(FullMeta, Fit(), workoutTypeOverride: WorkoutType.Treadmill);

		// Act
		var row = ActivityProjector.Project(input);

		// Assert
		row.WorkoutType.ShouldBe("treadmill");
		row.WorkoutRule.ShouldBe(RunClassifier.ManualOverrideRule);
		row.DecouplingPercent.ShouldBeNull();
	}

	[Fact]
	public void ProjectShouldIgnoreAManualOverrideOnANonRun()
	{
		// Arrange
		var input = Input("""{"activityType":{"typeKey":"strength_training"}}""", workoutTypeOverride: WorkoutType.Threshold);

		// Act
		var row = ActivityProjector.Project(input);

		// Assert
		row.WorkoutType.ShouldBeNull();
		row.WorkoutRule.ShouldBeNull();
	}

	private static FitValues Fit() => new()
	{
		HrSource = "strap",
		IsTreadmill = false,
		ZoneProfileId = 7,
		Z1S = 1,
		Z2S = 2,
		Z3S = 3,
		Z4S = 4,
		Z5S = 5,
		DecouplingPercent = 4.5m,
		Fastest1kS = 268.5m,
		Fastest5kS = 1490.2m,
	};

	private static ActivityInput Input(string meta, FitValues? fit = null, IReadOnlyList<RunClassificationRule>? rules = null, WorkoutType? workoutTypeOverride = null) =>
		new(42, Start, meta, fit is null ? null : "abc", fit is null ? null : 1, fit, rules ?? [], workoutTypeOverride);
}
