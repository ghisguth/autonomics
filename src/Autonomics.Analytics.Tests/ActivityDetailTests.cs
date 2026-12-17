using Autonomics.Analytics.Activities;
using Autonomics.Models;

using Shouldly;

using Xunit;

namespace Autonomics.Analytics.Tests;

/// <summary>The activity detail: the zones against the stored profile and the working sets of a strength session with its top set.</summary>
public sealed class ActivityDetailTests
{
	private static readonly DateOnly Day = new(2026, 12, 6);

	[Fact]
	public void ZonesShouldUseTheStoredProfileFloorsAndTheStoredSeconds()
	{
		// Arrange
		var facts = StrengthFacts(z1: 600, z2: 1200, z3: 900, z4: 240, z5: 60);

		// Act
		var detail = ActivityDetail.Calculate(new ActivityDetailFacts { Facts = facts, ZoneProfile = Profile() });

		// Assert
		detail.Zones
			.Select(z => (z.Zone, z.FloorBpm, z.CeilingBpm, z.Minutes, z.Percent))
			.ShouldBe(
			[
				(1, 95, 113, 10.0m, 20.0m),
				(2, 114, 132, 20.0m, 40.0m),
				(3, 133, 151, 15.0m, 30.0m),
				(4, 152, 170, 4.0m, 8.0m),
				(5, 171, null, 1.0m, 2.0m),
			]);
	}

	[Fact]
	public void AllZeroZoneSecondsShouldGiveZeroMinutesAndNoPercent()
	{
		// Arrange
		var facts = StrengthFacts(z1: 0, z2: 0, z3: 0, z4: 0, z5: 0);

		// Act
		var detail = ActivityDetail.Calculate(new ActivityDetailFacts { Facts = facts, ZoneProfile = Profile() });

		// Assert
		detail.Zones.Select(z => z.Minutes).ShouldBe([0.0m, 0.0m, 0.0m, 0.0m, 0.0m]);
		detail.Zones.Select(z => z.Percent).ShouldBe([null, null, null, null, null]);
	}

	[Fact]
	public void WithoutZoneSecondsTheZonesShouldBeEmpty()
	{
		// Act
		var detail = ActivityDetail.Calculate(new ActivityDetailFacts { Facts = StrengthFacts(), ZoneProfile = Profile() });

		// Assert
		detail.Zones.ShouldBeEmpty();
	}

	[Fact]
	public void ZoneSecondsWithoutAProfileShouldGiveEmptyZones()
	{
		// Arrange
		var facts = StrengthFacts(z1: 600, z2: 1200, z3: 900, z4: 240, z5: 60);

		// Act
		var detail = ActivityDetail.Calculate(new ActivityDetailFacts { Facts = facts, ZoneProfile = null });

		// Assert
		detail.Zones.ShouldBeEmpty();
	}

	[Fact]
	public void BenchPressShouldMarkTheHeaviestSetAndThenTheMostReps()
	{
		// Arrange
		var facts = StrengthFacts();
		var sets = new List<FitSetFacts>
		{
			new("BenchPress", "Bench Press", 8, 80m, null),
			new("BenchPress", "Bench Press", 6, 85m, null),
			new("BenchPress", "Bench Press", 7, 85m, null),
			new("BenchPress", "Bench Press", 8, 82.5m, null),
		};

		// Act
		var detail = ActivityDetail.Calculate(new ActivityDetailFacts { Facts = facts, FitSets = sets });

		// Assert
		var exercise = detail.StrengthExercises.ShouldNotBeNull().ShouldHaveSingleItem();
		exercise.Exercise.ShouldBe("Bench Press");
		exercise.Sets.Select(s => s.SetNumber).ShouldBe([1, 2, 3, 4]);
		exercise.Sets.Select(s => s.TopSet).ShouldBe([false, false, true, false]);
	}

	[Fact]
	public void BodyweightSetsShouldRankByRepsAndTheEarliestOfTwoTies()
	{
		// Arrange
		var facts = StrengthFacts();
		var sets = new List<FitSetFacts>
		{
			new("PullUp", "Pull Up", 8, null, null),
			new("PullUp", "Pull Up", 10, null, null),
			new("PullUp", "Pull Up", 10, null, null),
		};

		// Act
		var detail = ActivityDetail.Calculate(new ActivityDetailFacts { Facts = facts, FitSets = sets });

		// Assert
		var exercise = detail.StrengthExercises.ShouldNotBeNull().ShouldHaveSingleItem();
		exercise.Sets.Select(s => s.TopSet).ShouldBe([false, true, false]);
	}

	[Fact]
	public void AZeroWeightSetShouldBeNullAndRankBelowAWeightedOne()
	{
		// Arrange
		var facts = StrengthFacts();
		var sets = new List<FitSetFacts>
		{
			new("PullUp", "Pull Up", 8, 0m, null),
			new("PullUp", "Pull Up", 10, null, null),
		};

		// Act
		var detail = ActivityDetail.Calculate(new ActivityDetailFacts { Facts = facts, FitSets = sets });

		// Assert
		var exercise = detail.StrengthExercises.ShouldNotBeNull().ShouldHaveSingleItem();
		exercise.Sets.Select(s => s.WeightKg).ShouldBe([null, null]);
		exercise.Sets.Select(s => s.TopSet).ShouldBe([false, true]);
	}

	[Fact]
	public void ExercisesShouldKeepTheirFirstAppearanceOrder()
	{
		// Arrange
		var facts = StrengthFacts();
		var sets = new List<FitSetFacts>
		{
			new("Squat", "A", 5, 60m, null),
			new("Crunch", "B", 10, 10m, null),
			new("Squat", "A", 6, 60m, null),
		};

		// Act
		var detail = ActivityDetail.Calculate(new ActivityDetailFacts { Facts = facts, FitSets = sets });

		// Assert
		var exercises = detail.StrengthExercises.ShouldNotBeNull();
		exercises.Select(e => e.Exercise).ShouldBe(["A", "B"]);
		exercises[0].Sets.Select(s => s.SetNumber).ShouldBe([1, 2]);
		exercises[1].Sets.Select(s => s.SetNumber).ShouldBe([1]);
	}

	[Fact]
	public void WeightAndDurationShouldRoundToOneDecimal()
	{
		// Arrange
		var facts = StrengthFacts();
		var sets = new List<FitSetFacts> { new("Squat", "A", 5, 20.4375m, 35.857m) };

		// Act
		var detail = ActivityDetail.Calculate(new ActivityDetailFacts { Facts = facts, FitSets = sets });

		// Assert
		var set = detail.StrengthExercises.ShouldNotBeNull().Single().Sets.ShouldHaveSingleItem();
		set.WeightKg.ShouldBe(20.4m);
		set.DurationS.ShouldBe(35.9m);
	}

	[Fact]
	public void CardioNullAndUnknownSetsShouldLeaveNoExercises()
	{
		// Arrange
		var facts = StrengthFacts();
		var sets = new List<FitSetFacts>
		{
			new("Cardio", "Cardio", null, null, 247.49m),
			new(null, "A", 5, 60m, null),
			new("Unknown", "Unknown", 5, 60m, null),
			new("Squat", "Unknown", 5, 60m, null),
		};

		// Act
		var detail = ActivityDetail.Calculate(new ActivityDetailFacts { Facts = facts, FitSets = sets });

		// Assert
		detail.StrengthExercises.ShouldNotBeNull().ShouldBeEmpty();
	}

	[Fact]
	public void WithoutFitSetsTheStrengthExercisesShouldBeNull()
	{
		// Act
		var detail = ActivityDetail.Calculate(new ActivityDetailFacts { Facts = StrengthFacts() });

		// Assert
		detail.StrengthExercises.ShouldBeNull();
	}

	[Fact]
	public void ANonStrengthKindShouldGiveNullEvenWithSets()
	{
		// Arrange
		var facts = StrengthFacts();
		facts = new ActivityFacts
		{
			ActivityId = facts.ActivityId,
			StartTimeLocal = facts.StartTimeLocal,
			Date = facts.Date,
			TypeKey = "hiking",
			HrSource = facts.HrSource,
		};
		var sets = new List<FitSetFacts> { new("Squat", "A", 5, 60m, null) };

		// Act
		var detail = ActivityDetail.Calculate(new ActivityDetailFacts { Facts = facts, FitSets = sets });

		// Assert
		detail.StrengthExercises.ShouldBeNull();
	}

	[Fact]
	public void TheDetailShouldCarryTheManualOverrideFlag()
	{
		// Arrange
		var facts = StrengthFacts();

		// Act
		var overridden = ActivityDetail.Calculate(new ActivityDetailFacts { Facts = facts, WorkoutTypeOverridden = true });
		var plain = ActivityDetail.Calculate(new ActivityDetailFacts { Facts = facts });

		// Assert
		overridden.WorkoutTypeOverridden.ShouldBeTrue();
		plain.WorkoutTypeOverridden.ShouldBeFalse();
	}

	private static ActivityFacts StrengthFacts(int? z1 = null, int? z2 = null, int? z3 = null, int? z4 = null, int? z5 = null) => new()
	{
		ActivityId = 1,
		StartTimeLocal = Day.ToDateTime(new TimeOnly(18, 0)),
		Date = Day,
		TypeKey = "strength_training",
		HrSource = "optical",
		Z1S = z1,
		Z2S = z2,
		Z3S = z3,
		Z4S = z4,
		Z5S = z5,
	};

	private static HrZoneProfileDto Profile() => new()
	{
		Id = 7,
		ValidFrom = new DateOnly(2026, 1, 1),
		Method = HrZoneMethod.PercentMax,
		MaxHrBpm = 190,
		RestingHrBpm = 50,
		Z1Floor = 95,
		Z2Floor = 114,
		Z3Floor = 133,
		Z4Floor = 152,
		Z5Floor = 171,
	};
}
