using Autonomics.Controllers;
using Autonomics.Models;

using Shouldly;

using Xunit;

namespace Autonomics.Tests.Controllers;

public sealed class SettingsValidatorTests
{
	[Theory]
	[InlineData(0.0, 80.0, 55.0, "targets.weightMinKg", "Must be above 0 and at most 1000.")]
	[InlineData(-70.0, 80.0, 55.0, "targets.weightMinKg", "Must be above 0 and at most 1000.")]
	[InlineData(1e30, null, null, "targets.weightMinKg", "Must be above 0 and at most 1000.")]
	[InlineData(null, 0.0, null, "targets.weightMaxKg", "Must be above 0 and at most 1000.")]
	[InlineData(null, -80.0, null, "targets.weightMaxKg", "Must be above 0 and at most 1000.")]
	[InlineData(70.0, 1001.0, 55.0, "targets.weightMaxKg", "Must be above 0 and at most 1000.")]
	[InlineData(70.0, 80.0, 0.0, "targets.leanMassFloorKg", "Must be above 0 and at most 1000.")]
	[InlineData(70.0, 80.0, -55.0, "targets.leanMassFloorKg", "Must be above 0 and at most 1000.")]
	[InlineData(70.0, 80.0, 70.0, "targets.leanMassFloorKg", "Must be below the weight band.")]
	[InlineData(70.0, 80.0, 75.0, "targets.leanMassFloorKg", "Must be below the weight band.")]
	[InlineData(null, 80.0, 80.0, "targets.leanMassFloorKg", "Must be below the weight band.")]
	[InlineData(70.0, null, 72.0, "targets.leanMassFloorKg", "Must be below the weight band.")]
	public void ValidateShouldRejectANonPositiveOrHugeTargetOrALeanFloorNotBelowTheBand(double? min, double? max, double? floor, string field, string message)
	{
		// Act
		var errors = SettingsValidator.Validate(Settings(min, max, floor));

		// Assert
		errors.Keys.ShouldBe([field]);
		errors[field].ShouldBe([message]);
	}

	// passes-at-base: targets that are null, in range and in order were valid before and stay valid
	[Theory]
	[InlineData(null, null, null)]
	[InlineData(70.0, 80.0, 55.0)]
	[InlineData(70.0, 70.0, 69.9)]
	[InlineData(null, 80.0, 79.9)]
	[InlineData(70.0, null, 69.9)]
	[InlineData(1000.0, 1000.0, 999.0)]
	[InlineData(0.1, 0.2, null)]
	public void ValidateShouldAcceptNullOrInRangeTargetsInOrder(double? min, double? max, double? floor)
	{
		// Act
		var errors = SettingsValidator.Validate(Settings(min, max, floor));

		// Assert
		errors.ShouldBeEmpty();
	}

	[Theory]
	[InlineData(-1, "targets.plannedQualityRunsPerWeek")]
	[InlineData(8, "targets.plannedQualityRunsPerWeek")]
	[InlineData(-1, "targets.plannedLongRunsPerWeek")]
	[InlineData(8, "targets.plannedLongRunsPerWeek")]
	[InlineData(-1, "targets.plannedStrengthSessionsMin")]
	[InlineData(8, "targets.plannedStrengthSessionsMin")]
	[InlineData(-1, "targets.plannedStrengthSessionsPerWeek")]
	[InlineData(8, "targets.plannedStrengthSessionsPerWeek")]
	public void ValidateShouldRejectAWeeklyTemplateCountOutsideZeroToSeven(int value, string field)
	{
		// Arrange: one field out of range, the rest at the defaults and in order.
		var targets = field switch
		{
			"targets.plannedQualityRunsPerWeek" => new TargetSettings { PlannedQualityRunsPerWeek = value },
			"targets.plannedLongRunsPerWeek" => new TargetSettings { PlannedLongRunsPerWeek = value },
			"targets.plannedStrengthSessionsMin" => new TargetSettings { PlannedStrengthSessionsMin = value, PlannedStrengthSessionsPerWeek = 3 },
			_ => new TargetSettings { PlannedStrengthSessionsPerWeek = value, PlannedStrengthSessionsMin = 0 },
		};

		// Act
		var errors = SettingsValidator.Validate(new SettingsDto { Targets = targets });

		// Assert
		errors.Keys.ShouldBe([field]);
		errors[field].ShouldBe(["Must be between 0 and 7."]);
	}

	[Fact]
	public void ValidateShouldRejectAPlannedStrengthCountBelowTheMinimum()
	{
		// Act
		var errors = SettingsValidator.Validate(new SettingsDto { Targets = new TargetSettings { PlannedStrengthSessionsMin = 3, PlannedStrengthSessionsPerWeek = 2 } });

		// Assert
		errors.Keys.ShouldBe(["targets.plannedStrengthSessionsPerWeek"]);
		errors["targets.plannedStrengthSessionsPerWeek"].ShouldBe(["Must be at least plannedStrengthSessionsMin (3)."]);
	}

	[Fact]
	public void ValidateShouldRejectRouteRulesWithAnEmptyDuplicateNameABrokenPatternOrAReversedBand()
	{
		// Arrange
		var settings = new SettingsDto
		{
			RunClassification = new RunClassificationSettings
			{
				Routes =
				[
					new() { Name = string.Empty, NamePattern = "[" },
					new() { Name = "River", NamePattern = @"(?i)\briver\b", MinElevationGainM = 200, MaxElevationGainM = 50 },
					new() { Name = "River", NamePattern = @"(?i)\bhill\b" },
				],
			},
		};

		// Act
		var errors = SettingsValidator.Validate(settings);

		// Assert
		errors.Keys.ShouldBe(["runClassification.routes[0].name", "runClassification.routes[0].namePattern", "runClassification.routes[1].minElevationGainM", "runClassification.routes[2].name"]);
		errors["runClassification.routes[2].name"].ShouldBe(["'River' is used by more than one rule."]);
	}

	[Fact]
	public void ValidateShouldRejectANullRouteRule()
	{
		// Arrange
		var settings = new SettingsDto { RunClassification = new RunClassificationSettings { Routes = [null!] } };

		// Act
		var errors = SettingsValidator.Validate(settings);

		// Assert
		errors.Keys.ShouldBe(["runClassification.routes[0]"]);
		errors["runClassification.routes[0]"].ShouldBe(["Must not be null."]);
	}

	[Fact]
	public void ValidateShouldAcceptRouteRulesWithUniqueNamesValidPatternsAndOrderedBands()
	{
		// Arrange
		var settings = new SettingsDto
		{
			RunClassification = new RunClassificationSettings
			{
				Routes =
				[
					new() { Name = "River", NamePattern = @"(?i)\briver\b", MinElevationGainM = 0, MaxElevationGainM = 50 },
					new() { Name = "Hills" },
				],
			},
		};

		// Act
		var errors = SettingsValidator.Validate(settings);

		// Assert
		errors.ShouldBeEmpty();
	}

	[Theory]
	[InlineData(99, "runClassification.cadenceLockHrBpm", "Must be between 100 and 250.")]
	[InlineData(251, "runClassification.cadenceLockHrBpm", "Must be between 100 and 250.")]
	[InlineData(179, "runClassification.cadenceLockPaceSPerKm", "Must be between 180 and 900.")]
	[InlineData(901, "runClassification.cadenceLockPaceSPerKm", "Must be between 180 and 900.")]
	public void ValidateShouldRejectCadenceLockThresholdsOutsideTheirRange(int value, string field, string message)
	{
		// Arrange
		var runClassification = field == "runClassification.cadenceLockHrBpm"
			? new RunClassificationSettings { CadenceLockHrBpm = value }
			: new RunClassificationSettings { CadenceLockPaceSPerKm = value };

		// Act
		var errors = SettingsValidator.Validate(Settings(null, null, null, runClassification));

		// Assert
		errors.Keys.ShouldBe([field]);
		errors[field].ShouldBe([message]);
	}

	[Theory]
	[InlineData(100, 180)]
	[InlineData(162, 390)]
	[InlineData(250, 900)]
	public void ValidateShouldAcceptCadenceLockThresholdsInRange(int hrBpm, int paceSPerKm)
	{
		// Arrange
		var runClassification = new RunClassificationSettings { CadenceLockHrBpm = hrBpm, CadenceLockPaceSPerKm = paceSPerKm };

		// Act
		var errors = SettingsValidator.Validate(Settings(null, null, null, runClassification));

		// Assert
		errors.ShouldBeEmpty();
	}

	[Theory]
	[InlineData(79, "runClassification.z2MaxAvgHrBpm", "Must be between 80 and 220.")]
	[InlineData(221, "runClassification.z2MaxAvgHrBpm", "Must be between 80 and 220.")]
	[InlineData(-0.5, "runClassification.z2MaxZ4Min", "Must be between 0 and 120.")]
	[InlineData(120.5, "runClassification.z2MaxZ4Min", "Must be between 0 and 120.")]
	[InlineData(double.NaN, "runClassification.z2MaxZ4Min", "Must be between 0 and 120.")]
	public void ValidateShouldRejectZ2LimitsOutsideTheirRange(double value, string field, string message)
	{
		// Arrange
		var runClassification = field == "runClassification.z2MaxAvgHrBpm"
			? new RunClassificationSettings { Z2MaxAvgHrBpm = (int)value }
			: new RunClassificationSettings { Z2MaxZ4Min = value };

		// Act
		var errors = SettingsValidator.Validate(Settings(null, null, null, runClassification));

		// Assert
		errors.Keys.ShouldBe([field]);
		errors[field].ShouldBe([message]);
	}

	[Theory]
	[InlineData(80, 0.0)]
	[InlineData(130, 5.0)]
	[InlineData(220, 120.0)]
	public void ValidateShouldAcceptZ2LimitsInRange(int hrBpm, double z4Min)
	{
		// Arrange
		var runClassification = new RunClassificationSettings { Z2MaxAvgHrBpm = hrBpm, Z2MaxZ4Min = z4Min };

		// Act
		var errors = SettingsValidator.Validate(Settings(null, null, null, runClassification));

		// Assert
		errors.ShouldBeEmpty();
	}

	[Theory]
	[InlineData(0, 12, "strength.exercises[0].minReps", "Must be between 1 and 100.")]
	[InlineData(101, 12, "strength.exercises[0].minReps", "Must be between 1 and 100.")]
	[InlineData(8, 0, "strength.exercises[0].maxReps", "Must be between 1 and 100.")]
	[InlineData(8, 101, "strength.exercises[0].maxReps", "Must be between 1 and 100.")]
	[InlineData(12, 8, "strength.exercises[0].minReps", "Must not be above maxReps.")]
	public void ValidateShouldRejectStrengthRepRangesOutsideTheirBounds(int minReps, int maxReps, string field, string message)
	{
		// Act
		var errors = SettingsValidator.Validate(Settings(null, null, null, null, Strength(Exercise("Squat", minReps, maxReps))));

		// Assert
		errors.Keys.ShouldBe([field]);
		errors[field].ShouldBe([message]);
	}

	[Theory]
	[InlineData(0.0)]
	[InlineData(-2.5)]
	[InlineData(100.5)]
	public void ValidateShouldRejectANonPositiveOrHugeStrengthIncrement(double increment)
	{
		// Act
		var errors = SettingsValidator.Validate(Settings(null, null, null, null, Strength(Exercise("Squat", 8, 12, (decimal)increment))));

		// Assert
		errors.Keys.ShouldBe(["strength.exercises[0].incrementKg"]);
		errors["strength.exercises[0].incrementKg"].ShouldBe(["Must be above 0 and at most 100."]);
	}

	[Fact]
	public void ValidateShouldRejectAnEmptyDuplicateOrNullStrengthExercise()
	{
		// Act
		var empty = SettingsValidator.Validate(Settings(null, null, null, null, Strength(Exercise("   ", 8, 12))));
		var duplicate = SettingsValidator.Validate(Settings(null, null, null, null, Strength(Exercise("Leg Press", 8, 12), Exercise("leg press", 5, 9))));
		var nullEntry = SettingsValidator.Validate(Settings(null, null, null, null, Strength([null!])));

		// Assert
		empty.Keys.ShouldBe(["strength.exercises[0].exercise"]);
		empty["strength.exercises[0].exercise"].ShouldBe(["Must not be empty."]);
		duplicate.Keys.ShouldBe(["strength.exercises[1].exercise"]);
		duplicate["strength.exercises[1].exercise"].ShouldBe(["'leg press' is used by more than one exercise."]);
		nullEntry.Keys.ShouldBe(["strength.exercises[0]"]);
		nullEntry["strength.exercises[0]"].ShouldBe(["Must not be null."]);
	}

	// passes-at-base: an empty strength section was and stays valid, and so is any section the new rules accept
	[Fact]
	public void ValidateShouldAcceptAnEmptyOrInBoundsStrengthSection()
	{
		// Act
		var empty = SettingsValidator.Validate(Settings(null, null, null));
		var bounds = SettingsValidator.Validate(Settings(null, null, null, null, Strength(Exercise("Squat", 1, 100, 100m), Exercise("Pull Up", 100, 100))));

		// Assert
		empty.ShouldBeEmpty();
		bounds.ShouldBeEmpty();
	}

	[Theory]
	[InlineData("", "Must not be empty.")]
	[InlineData("   ", "Must not be empty.")]
	[InlineData(null, "Must be at most 80 characters.")]
	public void ValidateShouldRejectABlockWithAnEmptyOrOverlongName(string? name, string message)
	{
		// Act
		var errors = SettingsValidator.Validate(Settings(null, null, null, null, null, Calendar(Block(name: name ?? new string('x', 81)))));

		// Assert
		errors.Keys.ShouldBe(["trainingCalendar.blocks[0].name"]);
		errors["trainingCalendar.blocks[0].name"].ShouldBe([message]);
	}

	[Fact]
	public void ValidateShouldRejectAReversedBlockRangeAndADateOutsideTheBounds()
	{
		// Act
		var reversed = SettingsValidator.Validate(Settings(null, null, null, null, null, Calendar(Block(start: new DateOnly(2026, 4, 1), end: new DateOnly(2026, 3, 2)))));
		var tooEarly = SettingsValidator.Validate(Settings(null, null, null, null, null, Calendar(Block(start: new DateOnly(1899, 3, 2)))));
		var badRetest = SettingsValidator.Validate(Settings(null, null, null, null, null, Calendar(Block(retest: new DateOnly(2201, 1, 1)))));

		// Assert
		reversed["trainingCalendar.blocks[0].endDate"].ShouldBe(["Must not be before startDate."]);
		tooEarly["trainingCalendar.blocks[0].startDate"].ShouldBe(["Must be between 1900 and 2200."]);
		badRetest["trainingCalendar.blocks[0].retestDate"].ShouldBe(["Must be between 1900 and 2200."]);
	}

	[Fact]
	public void ValidateShouldRejectOverlappingBlocks()
	{
		// Act
		var errors = SettingsValidator.Validate(Settings(null, null, null, null, null, Calendar(Block(start: new DateOnly(2026, 3, 2), end: new DateOnly(2026, 3, 31)), Block(name: "Second", start: new DateOnly(2026, 3, 15), end: new DateOnly(2026, 4, 11)))));

		// Assert
		errors.Keys.ShouldBe(["trainingCalendar.blocks[1].startDate"]);
		errors["trainingCalendar.blocks[1].startDate"].ShouldBe(["Must not overlap an earlier block."]);
	}

	[Fact]
	public void ValidateShouldRejectAnEmptyOversizedOrUnknownWave()
	{
		// Act
		var empty = SettingsValidator.Validate(Settings(null, null, null, null, null, Calendar(Block(wave: []))));
		var oversized = SettingsValidator.Validate(Settings(null, null, null, null, null, Calendar(Block(wave: [.. Enumerable.Repeat(TrainingWeekType.Build, 53)]))));
		var unknown = SettingsValidator.Validate(Settings(null, null, null, null, null, Calendar(Block(wave: [(TrainingWeekType)99]))));

		// Assert
		empty["trainingCalendar.blocks[0].waveWeeks"].ShouldBe(["Give at least one week type or none."]);
		oversized["trainingCalendar.blocks[0].waveWeeks"].ShouldBe(["Must have at most 52 entries."]);
		unknown["trainingCalendar.blocks[0].waveWeeks"].ShouldBe(["Is not a known week type."]);
	}

	[Fact]
	public void ValidateShouldRejectARetestDateOutsideItsBlock()
	{
		// Act
		var before = SettingsValidator.Validate(Settings(null, null, null, null, null, Calendar(Block(retest: new DateOnly(2026, 3, 1)))));
		var after = SettingsValidator.Validate(Settings(null, null, null, null, null, Calendar(Block(retest: new DateOnly(2026, 4, 27)))));

		// Assert
		before["trainingCalendar.blocks[0].retestDate"].ShouldBe(["Must lie inside the block."]);
		after["trainingCalendar.blocks[0].retestDate"].ShouldBe(["Must lie inside the block."]);
	}

	[Fact]
	public void ValidateShouldRejectANullBlock()
	{
		// Act
		var errors = SettingsValidator.Validate(Settings(null, null, null, null, null, Calendar([null!])));

		// Assert
		errors["trainingCalendar.blocks[0]"].ShouldBe(["Must not be null."]);
	}

	[Fact]
	public void ValidateShouldRejectABlockContainedInAnEarlierLongerBlock()
	{
		// Act: the middle and last blocks sit inside the first block's year, and the sweep's running end must not shrink
		var errors = SettingsValidator.Validate(Settings(null, null, null, null, null, Calendar(
			Block(start: new DateOnly(2026, 1, 1), end: new DateOnly(2026, 12, 31)),
			Block(name: "Short block", start: new DateOnly(2026, 2, 1), end: new DateOnly(2026, 2, 28)),
			Block(name: "Inside", start: new DateOnly(2026, 11, 1), end: new DateOnly(2026, 11, 30)))));

		// Assert
		errors.Keys.ShouldBe(["trainingCalendar.blocks[1].startDate", "trainingCalendar.blocks[2].startDate"]);
		errors["trainingCalendar.blocks[1].startDate"].ShouldBe(["Must not overlap an earlier block."]);
		errors["trainingCalendar.blocks[2].startDate"].ShouldBe(["Must not overlap an earlier block."]);
	}

	[Fact]
	public void ValidateShouldRejectASingleDayBlockInsideAnEarlierBlock()
	{
		// Act
		var errors = SettingsValidator.Validate(Settings(null, null, null, null, null, Calendar(
			Block(start: new DateOnly(2026, 1, 1), end: new DateOnly(2026, 12, 31)),
			Block(name: "One day", start: new DateOnly(2026, 2, 1), end: new DateOnly(2026, 2, 1)))));

		// Assert
		errors.Keys.ShouldBe(["trainingCalendar.blocks[1].startDate"]);
		errors["trainingCalendar.blocks[1].startDate"].ShouldBe(["Must not overlap an earlier block."]);
	}

	[Fact]
	public void ValidateShouldNotLetARefusedStartDateOverlapALaterBlock()
	{
		// Act: the first block's start year is refused, so its range must never reach the overlap sweep
		var errors = SettingsValidator.Validate(Settings(null, null, null, null, null, Calendar(
			Block(start: new DateOnly(1899, 1, 1), end: new DateOnly(1900, 12, 31)),
			Block(name: "Refused neighbour", start: new DateOnly(1900, 6, 1), end: new DateOnly(1900, 6, 30)))));

		// Assert
		errors.Keys.ShouldBe(["trainingCalendar.blocks[0].startDate"]);
		errors["trainingCalendar.blocks[0].startDate"].ShouldBe(["Must be between 1900 and 2200."]);
	}

	[Fact]
	public void ValidateShouldNotLetARefusedEndDateOverlapALaterBlock()
	{
		// Act: the first block's end year is refused, so its range must never reach the overlap sweep
		var errors = SettingsValidator.Validate(Settings(null, null, null, null, null, Calendar(
			Block(start: new DateOnly(1999, 1, 1), end: new DateOnly(2201, 6, 30)),
			Block(name: "Later year", start: new DateOnly(2200, 1, 1), end: new DateOnly(2200, 12, 31)))));

		// Assert
		errors.Keys.ShouldBe(["trainingCalendar.blocks[0].endDate"]);
		errors["trainingCalendar.blocks[0].endDate"].ShouldBe(["Must be between 1900 and 2200."]);
	}

	// passes-at-base: an empty calendar section was and stays valid; this locks the accepted shapes of the new section
	[Fact]
	public void ValidateShouldAcceptAValidCalendarWithDefaultCustomOrAdjacentBlocks()
	{
		// Act
		var empty = SettingsValidator.Validate(Settings(null, null, null, null, null, Calendar()));
		var custom = SettingsValidator.Validate(Settings(null, null, null, null, null, Calendar(Block(retest: new DateOnly(2026, 4, 12), wave: [TrainingWeekType.Deload, TrainingWeekType.Test]))));
		var adjacent = SettingsValidator.Validate(Settings(null, null, null, null, null, Calendar(Block(end: new DateOnly(2026, 3, 31)), Block(name: "Second", start: new DateOnly(2026, 4, 1)))));

		// Assert
		empty.ShouldBeEmpty();
		custom.ShouldBeEmpty();
		adjacent.ShouldBeEmpty();
	}

	private static StrengthExerciseSetting Exercise(string name, int minReps, int maxReps, decimal? incrementKg = null) => new()
	{
		Exercise = name,
		MinReps = minReps,
		MaxReps = maxReps,
		IncrementKg = incrementKg,
	};

	private static StrengthSettings Strength(params StrengthExerciseSetting[] exercises) => new()
	{
		Exercises = exercises,
	};

	private static TrainingBlockSetting Block(string? name = null, DateOnly? start = null, DateOnly? end = null, DateOnly? retest = null, IReadOnlyList<TrainingWeekType>? wave = null) => new()
	{
		Name = name ?? "Base",
		StartDate = start ?? new DateOnly(2026, 3, 2),
		EndDate = end ?? new DateOnly(2026, 4, 26),
		RetestDate = retest,
		WaveWeeks = wave,
	};

	private static TrainingCalendarSettings Calendar(params TrainingBlockSetting[] blocks) => new()
	{
		Blocks = blocks,
	};

	private static SettingsDto Settings(double? min, double? max, double? floor, RunClassificationSettings? runClassification = null, StrengthSettings? strength = null, TrainingCalendarSettings? trainingCalendar = null) => new()
	{
		Targets = new TargetSettings { WeightMinKg = min, WeightMaxKg = max, LeanMassFloorKg = floor },
		RunClassification = runClassification ?? new RunClassificationSettings(),
		Strength = strength ?? new StrengthSettings(),
		TrainingCalendar = trainingCalendar ?? new TrainingCalendarSettings(),
	};
}
