using Autonomics.Analytics.Projections;
using Autonomics.Models;

using Shouldly;

using Xunit;

namespace Autonomics.Analytics.Tests;

public sealed class RunClassifierTests
{
	private static readonly IReadOnlyList<RunClassificationRule> Defaults = new RunClassificationSettings().Rules;

	[Fact]
	public void ClassifyShouldGiveNoTypeToAnActivityThatIsNotARun()
	{
		// Arrange
		var facts = Facts() with { IsRun = false, TypeKey = "strength_training" };

		// Act
		var result = RunClassifier.Classify(facts, [Rule("Any", WorkoutType.Sprint)]);

		// Assert
		result.ShouldBe(new RunClassification(null, null));
	}

	[Fact]
	public void ClassifyShouldGiveOtherWithoutARuleWhenNothingMatches()
	{
		// Arrange
		var rules = new[] { Rule("Trail", WorkoutType.Trail, typeKeys: ["trail_running"]) };

		// Act
		var result = RunClassifier.Classify(Facts(), rules);

		// Assert
		result.ShouldBe(new RunClassification(WorkoutType.Other, null));
	}

	[Fact]
	public void ClassifyShouldGiveOtherWithoutARuleWhenThereAreNoRules()
	{
		// Arrange / Act
		var result = RunClassifier.Classify(Facts(), []);

		// Assert
		result.ShouldBe(new RunClassification(WorkoutType.Other, null));
	}

	[Fact]
	public void ClassifyShouldGiveATreadmillRunItsTypeBeforeAnyRule()
	{
		// Arrange: a name rule that would match a hard session, and a type-key rule for the treadmill.
		var facts = Facts() with { TypeKey = "treadmill_running", Name = "Threshold" };
		var rules = new[] { Rule("Threshold", WorkoutType.Threshold, namePattern: @"(?i)\bthreshold\b") };

		// Act
		var result = RunClassifier.Classify(facts, rules);

		// Assert
		result.ShouldBe(new RunClassification(WorkoutType.Treadmill, null));
	}

	[Fact]
	public void ClassifyShouldTreatAFitTreadmillSubSportAsATreadmillRun()
	{
		// Arrange: the meta says plain running; only the FIT session knows it was a treadmill.
		var facts = Facts() with { IsTreadmill = true };

		// Act
		var result = RunClassifier.Classify(facts, [Rule("Any", WorkoutType.Sprint)]);

		// Assert
		result.ShouldBe(new RunClassification(WorkoutType.Treadmill, null));
	}

	[Fact]
	public void ClassifyShouldUseTheFirstMatchingRule()
	{
		// Arrange
		var rules = new[] { Rule("Never", WorkoutType.Trail, typeKeys: ["trail_running"]), Rule("First", WorkoutType.Sprint), Rule("Second", WorkoutType.Threshold) };

		// Act
		var result = RunClassifier.Classify(Facts(), rules);

		// Assert
		result.ShouldBe(new RunClassification(WorkoutType.Sprint, "First"));
	}

	[Fact]
	public void ClassifyShouldMatchAnyRunWhenTheRuleHasNoPredicate()
	{
		// Arrange
		var facts = Facts() with { TypeKey = null, Name = null, DistanceM = null, DurationS = null, ElevationGainM = null, Zones = null };

		// Act
		var result = RunClassifier.Classify(facts, [Rule("Any", WorkoutType.BaseRecovery)]);

		// Assert
		result.ShouldBe(new RunClassification(WorkoutType.BaseRecovery, "Any"));
	}

	[Theory]
	[InlineData("trail_running", true)]
	[InlineData("Trail_Running", false)]
	[InlineData("running", false)]
	[InlineData(null, false)]
	public void ClassifyShouldMatchTheTypeKeys(string? typeKey, bool matches)
	{
		// Arrange
		var rule = Rule("Keys", WorkoutType.Trail, typeKeys: ["trail_running", "ultra_run"]);

		// Act
		var result = RunClassifier.Classify(Facts() with { TypeKey = typeKey }, [rule]);

		// Assert
		(result.Rule == "Keys").ShouldBe(matches);
	}

	[Theory]
	[InlineData(18000.0, true)]
	[InlineData(17999.9, false)]
	[InlineData(null, false)]
	public void ClassifyShouldApplyTheMinimumDistanceInclusively(double? distance, bool matches)
	{
		// Arrange
		var rule = Rule("Long", WorkoutType.LongZ2, minDistanceM: 18000);

		// Act
		var result = RunClassifier.Classify(Facts() with { DistanceM = (decimal?)distance }, [rule]);

		// Assert
		(result.Rule == "Long").ShouldBe(matches);
	}

	[Theory]
	[InlineData(5000.0, true)]
	[InlineData(5000.1, false)]
	[InlineData(null, false)]
	public void ClassifyShouldApplyTheMaximumDistanceInclusively(double? distance, bool matches)
	{
		// Arrange
		var rule = Rule("Short", WorkoutType.Sprint, maxDistanceM: 5000);

		// Act
		var result = RunClassifier.Classify(Facts() with { DistanceM = (decimal?)distance }, [rule]);

		// Assert
		(result.Rule == "Short").ShouldBe(matches);
	}

	[Theory]
	[InlineData(1e30, true)]
	[InlineData(-1e30, false)]
	public void ClassifyShouldCompareBoundsBeyondTheDecimalRange(double bound, bool matches)
	{
		// Arrange: the settings validator accepts any double.
		var rule = Rule("Huge", WorkoutType.Sprint, minDistanceM: -1e30, maxDistanceM: bound);

		// Act
		var result = RunClassifier.Classify(Facts(), [rule]);

		// Assert
		(result.Rule == "Huge").ShouldBe(matches);
	}

	[Theory]
	[InlineData(1800.0, true)]
	[InlineData(1799.0, false)]
	[InlineData(null, false)]
	public void ClassifyShouldApplyTheMinimumDuration(double? duration, bool matches)
	{
		// Arrange
		var rule = Rule("Long", WorkoutType.LongZ2, minDurationS: 1800);

		// Act
		var result = RunClassifier.Classify(Facts() with { DurationS = (decimal?)duration }, [rule]);

		// Assert
		(result.Rule == "Long").ShouldBe(matches);
	}

	[Theory]
	[InlineData(600.0, true)]
	[InlineData(601.0, false)]
	[InlineData(null, false)]
	public void ClassifyShouldApplyTheMaximumDuration(double? duration, bool matches)
	{
		// Arrange
		var rule = Rule("Short", WorkoutType.Sprint, maxDurationS: 600);

		// Act
		var result = RunClassifier.Classify(Facts() with { DurationS = (decimal?)duration }, [rule]);

		// Assert
		(result.Rule == "Short").ShouldBe(matches);
	}

	[Theory]
	[InlineData(100.0, 10000.0, true)]
	[InlineData(99.0, 10000.0, false)]
	[InlineData(null, 10000.0, false)]
	[InlineData(100.0, null, false)]
	[InlineData(100.0, 0.0, false)]
	public void ClassifyShouldApplyTheMinimumElevationGainPerKilometre(double? gain, double? distance, bool matches)
	{
		// Arrange: 100 m over 10 km is 10 m/km.
		var rule = Rule("Hilly", WorkoutType.Trail, minElevationGainMPerKm: 10);

		// Act
		var result = RunClassifier.Classify(Facts() with { ElevationGainM = (decimal?)gain, DistanceM = (decimal?)distance }, [rule]);

		// Assert
		(result.Rule == "Hilly").ShouldBe(matches);
	}

	[Theory]
	[InlineData(100.0, 10000.0, true)]
	[InlineData(101.0, 10000.0, false)]
	[InlineData(null, 10000.0, false)]
	[InlineData(0.0, 0.0, false)]
	public void ClassifyShouldApplyTheMaximumElevationGainPerKilometre(double? gain, double? distance, bool matches)
	{
		// Arrange
		var rule = Rule("Flat", WorkoutType.BaseRecovery, maxElevationGainMPerKm: 10);

		// Act
		var result = RunClassifier.Classify(Facts() with { ElevationGainM = (decimal?)gain, DistanceM = (decimal?)distance }, [rule]);

		// Assert
		(result.Rule == "Flat").ShouldBe(matches);
	}

	[Theory]
	[InlineData(600, true)]
	[InlineData(599, false)]
	[InlineData(null, false)]
	public void ClassifyShouldApplyTheSecondsInTheNamedZone(int? seconds, bool matches)
	{
		// Arrange
		var rule = Rule("Zone4", WorkoutType.Threshold, zone: 4, minZoneS: 600);
		var zones = seconds is null ? new int?[] { 1, 2, 3, null, 5 } : [1, 2, 3, seconds, 5];

		// Act
		var result = RunClassifier.Classify(Facts() with { Zones = zones }, [rule]);

		// Assert
		(result.Rule == "Zone4").ShouldBe(matches);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(4)]
	public void ClassifyShouldFailAZoneRuleWhenTheZoneIsOutsideTheStoredZones(int zone)
	{
		// Arrange
		var rule = Rule("Zone4", WorkoutType.Threshold, zone: zone, minZoneS: 600);

		// Act
		var result = RunClassifier.Classify(Facts() with { Zones = [1, 2, 3] }, [rule]);

		// Assert
		(result.Rule == "Zone4").ShouldBeFalse();
	}

	[Fact]
	public void ClassifyShouldMatchARuleOnTheFirstZone()
	{
		// Arrange: zone 1 of 5 holds 100 s; 99 s keeps the seconds seam out of the match so only the lower bound is pinned.
		var rule = Rule("Zone1", WorkoutType.BaseRecovery, zone: 1, minZoneS: 99);

		// Act
		var result = RunClassifier.Classify(Facts(), [rule]);

		// Assert
		result.Rule.ShouldBe("Zone1");
	}

	[Fact]
	public void ClassifyShouldMatchARuleOnTheLastZone()
	{
		// Arrange: zone 5 of 5 holds 500 s; 499 s keeps the seconds seam out of the match so only the upper bound is pinned.
		var rule = Rule("Zone5", WorkoutType.Threshold, zone: 5, minZoneS: 499);

		// Act
		var result = RunClassifier.Classify(Facts(), [rule]);

		// Assert
		result.Rule.ShouldBe("Zone5");
	}

	[Fact]
	public void ClassifyShouldFailAZoneRuleWhenThereAreNoZones()
	{
		// Arrange
		var rule = Rule("Zone4", WorkoutType.Threshold, zone: 4, minZoneS: 0);

		// Act
		var result = RunClassifier.Classify(Facts() with { Zones = null }, [rule]);

		// Assert
		result.ShouldBe(new RunClassification(WorkoutType.Other, null));
	}

	[Theory]
	[InlineData(true, true, true)]
	[InlineData(true, false, false)]
	[InlineData(false, false, true)]
	[InlineData(false, true, false)]
	public void ClassifyShouldMatchTheStructuredWorkoutFlag(bool wanted, bool structured, bool matches)
	{
		// Arrange
		var rule = Rule("Flag", WorkoutType.Intervals, structuredWorkout: wanted);

		// Act
		var result = RunClassifier.Classify(Facts() with { StructuredWorkout = structured }, [rule]);

		// Assert
		(result.Rule == "Flag").ShouldBe(matches);
	}

	[Theory]
	[InlineData("Easy Tempo", true)]
	[InlineData("easy tempo", false)]
	[InlineData(null, false)]
	public void ClassifyShouldMatchTheNamePatternWithoutIgnoringCaseByDefault(string? name, bool matches)
	{
		// Arrange
		var rule = Rule("Name", WorkoutType.Threshold, namePattern: "Tempo");

		// Act
		var result = RunClassifier.Classify(Facts() with { Name = name }, [rule]);

		// Assert
		(result.Rule == "Name").ShouldBe(matches);
	}

	[Fact]
	public void ClassifyShouldRequireEveryPredicateOfARule()
	{
		// Arrange
		var rule = Rule("Both", WorkoutType.LongZ2, minDistanceM: 18000, namePattern: "(?i)long");

		// Act
		var nameOnly = RunClassifier.Classify(Facts() with { Name = "Long" }, [rule]);
		var distanceOnly = RunClassifier.Classify(Facts() with { DistanceM = 20000 }, [rule]);
		var both = RunClassifier.Classify(Facts() with { Name = "Long", DistanceM = 20000 }, [rule]);

		// Assert
		nameOnly.Rule.ShouldBeNull();
		distanceOnly.Rule.ShouldBeNull();
		both.Rule.ShouldBe("Both");
	}

	[Fact]
	public void ClassifyShouldTreatARegexTimeoutAsNoMatchAndGoOn()
	{
		// Arrange: catastrophic backtracking against the 100 ms limit.
		var rules = new[] { Rule("Slow", WorkoutType.Sprint, namePattern: "^(a+)+$"), Rule("Next", WorkoutType.Threshold) };
		var name = new string('a', 64) + "!";

		// Act
		var result = RunClassifier.Classify(Facts() with { Name = name }, rules);

		// Assert
		result.ShouldBe(new RunClassification(WorkoutType.Threshold, "Next"));
	}

	[Theory]
	[InlineData("Place - Sprints", "sprint", "Sprint")]
	[InlineData("Place - Sprint 8x100", "sprint", "Sprint")]
	[InlineData("Place - VO2 Max", "vo2max", "VO2 max")]
	[InlineData("Place - VO2max 5x3", "vo2max", "VO2 max")]
	[InlineData("W12D3-Intervals", "intervals", "Intervals")]
	[InlineData("Place - Interval Run", "intervals", "Intervals")]
	[InlineData("Place - Fartlek", "intervals", "Intervals")]
	[InlineData("Place - 6x800m", "intervals", "Intervals")]
	[InlineData("Place - Threshold Run Z4", "threshold", "Threshold")]
	[InlineData("Place - Threshold Long Run", "threshold", "Threshold")]
	[InlineData("Place - Long Run", "longZ2", "Long run (named)")]
	[InlineData("Long run", "longZ2", "Long run (named)")]
	[InlineData("Place - long-run", "longZ2", "Long run (named)")]
	[InlineData("Place - LongRun", "longZ2", "Long run (named)")]
	[InlineData("Long Beach Running", "other", null)]
	[InlineData("Long", "other", null)]
	[InlineData("Base Run Z2 5K", "baseRecovery", "Base / recovery")]
	[InlineData("Recovery", "baseRecovery", "Base / recovery")]
	[InlineData("Place - Baseline", "other", null)]
	[InlineData("Place - Along Ridge", "other", null)]
	[InlineData("Place - Running", "other", null)]
	[InlineData("Morning Run", "other", null)]
	public void ClassifyShouldBucketTheNamesOfThePocLabelledRunsWithTheDefaultRules(string name, string expected, string? rule)
	{
		// Arrange
		var facts = Facts() with { Name = name };

		// Act
		var result = RunClassifier.Classify(facts, Defaults);

		// Assert
		RunClassifier.WireName(result.Type!.Value).ShouldBe(expected);
		result.Rule.ShouldBe(rule);
	}

	[Fact]
	public void ClassifyShouldCallAnUnnamed22KilometreTrailRunALongRunWithTheDefaultRules()
	{
		// Arrange
		var facts = Facts() with { TypeKey = "trail_running", Name = null, DistanceM = 22000 };

		// Act
		var result = RunClassifier.Classify(facts, Defaults);

		// Assert
		result.ShouldBe(new RunClassification(WorkoutType.LongZ2, "Long run (>= 18 km)"));
	}

	[Fact]
	public void ClassifyShouldCallAShortUnnamedTrailRunATrailRunWithTheDefaultRules()
	{
		// Arrange
		var facts = Facts() with { TypeKey = "trail_running", Name = "Place", DistanceM = 9000 };

		// Act
		var result = RunClassifier.Classify(facts, Defaults);

		// Assert
		result.ShouldBe(new RunClassification(WorkoutType.Trail, "Trail run"));
	}

	[Fact]
	public void WireNameShouldBeTheJsonNameOfEveryWorkoutType()
	{
		// Arrange / Act
		var names = Enum.GetValues<WorkoutType>().Select(RunClassifier.WireName).ToArray();

		// Assert
		names.ShouldBe(["threshold", "intervals", "vo2max", "sprint", "longZ2", "baseRecovery", "trail", "treadmill", "other"]);
	}

	[Fact]
	public void DefaultRulesShouldBeTheEightRulesOfTheDecisionInOrder()
	{
		// Arrange / Act
		var names = Defaults.Select(r => r.Name).ToArray();

		// Assert
		names.ShouldBe(["Sprint", "VO2 max", "Intervals", "Threshold", "Long run (named)", "Base / recovery", "Long run (>= 18 km)", "Trail run"]);
	}

	private static RunFacts Facts() => new()
	{
		IsRun = true,
		TypeKey = "running",
		Name = "Morning Run",
		DistanceM = 10000m,
		DurationS = 3000m,
		ElevationGainM = 50m,
		Zones = [100, 200, 300, 400, 500],
		StructuredWorkout = false,
	};

	private static RunClassificationRule Rule(
		string name,
		WorkoutType type,
		IReadOnlyList<string>? typeKeys = null,
		double? minDistanceM = null,
		double? maxDistanceM = null,
		double? minDurationS = null,
		double? maxDurationS = null,
		double? minElevationGainMPerKm = null,
		double? maxElevationGainMPerKm = null,
		int? zone = null,
		int? minZoneS = null,
		bool? structuredWorkout = null,
		string? namePattern = null) => new()
		{
			Name = name,
			WorkoutType = type,
			TypeKeys = typeKeys ?? [],
			MinDistanceM = minDistanceM,
			MaxDistanceM = maxDistanceM,
			MinDurationS = minDurationS,
			MaxDurationS = maxDurationS,
			MinElevationGainMPerKm = minElevationGainMPerKm,
			MaxElevationGainMPerKm = maxElevationGainMPerKm,
			Zone = zone,
			MinZoneS = minZoneS,
			StructuredWorkout = structuredWorkout,
			NamePattern = namePattern,
		};
}
