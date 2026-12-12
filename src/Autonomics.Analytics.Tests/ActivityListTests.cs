using Autonomics.Analytics.Activities;
using Autonomics.Analytics.Strength;
using Autonomics.Models;

using Shouldly;

using Xunit;

namespace Autonomics.Analytics.Tests;

public sealed class ActivityListTests
{
	private static readonly DateOnly Monday = new(2026, 12, 7);

	[Fact]
	public void CalculateShouldOrderByStartTimeThenIdAndDropRowsOutsideTheRange()
	{
		// Arrange
		var late = Facts(3, Monday.AddDays(1), "hiking");
		var tieB = Facts(2, Monday, "running", "base");
		var tieA = Facts(1, Monday, "lap_swimming");
		var outside = Facts(4, Monday.AddDays(9), "hiking");

		// Act
		var response = ActivityList.Calculate(Monday, Monday.AddDays(6), [late, tieB, outside, tieA]);

		// Assert
		response.Activities.Select(a => a.ActivityId).ShouldBe([1L, 2L, 3L]);
		response.Activities.Select(a => a.Kind).ShouldBe([ActivityKind.Swim, ActivityKind.Run, ActivityKind.Other]);
	}

	[Fact]
	public void CalculateShouldKeepMissingValuesNullAndRoundTheRest()
	{
		// Arrange
		var bare = Facts(1, Monday, "hiking");
		var full = new ActivityFacts
		{
			ActivityId = 2,
			StartTimeLocal = Monday.AddDays(1).ToDateTime(new TimeOnly(8, 0)),
			Date = Monday.AddDays(1),
			TypeKey = "running",
			WorkoutType = "longZ2",
			HrSource = "optical",
			DistanceM = 21097.5m,
			AvgSpeedMps = 2.5m,
			Z2S = 100,
			Z5S = 0,
		};

		// Act
		var activities = ActivityList.Calculate(Monday, Monday.AddDays(6), [bare, full]).Activities;

		// Assert
		activities[0].DistanceM.ShouldBeNull();
		activities[0].AvgPaceSPerKm.ShouldBeNull();
		activities[0].Z1Min.ShouldBeNull();
		activities[0].WorkoutType.ShouldBeNull();
		activities[1].DistanceM.ShouldBe(21098m);
		activities[1].AvgPaceSPerKm.ShouldBe(400m);
		activities[1].WorkoutType.ShouldBe("longZ2");
		activities[1].Z2Min.ShouldBe(1.7m);
		activities[1].Z5Min.ShouldBe(0m);
		activities[1].Z3Min.ShouldBeNull();
	}

	[Fact]
	public void CalculateShouldLeaveThePaceNullForAZeroSpeed()
	{
		// Arrange
		var still = Facts(1, Monday, "hiking");

		// Act
		var activity = ActivityList.Calculate(Monday, Monday, [new ActivityFacts { ActivityId = 1, StartTimeLocal = still.StartTimeLocal, Date = still.Date, HrSource = "unknown", AvgSpeedMps = 0m }]).Activities.Single();

		// Assert
		activity.AvgPaceSPerKm.ShouldBeNull();
	}

	[Fact]
	public void CalculateShouldSumStrengthEntriesAndMergeExercisesInEntryOrder()
	{
		// Arrange
		var session = Facts(1, Monday, "strength_training", sets:
		[
			new StrengthSetFacts { Exercise = "Squat", Category = "SQUAT", Sets = 3, Reps = 30, MaxWeightKg = 20m, VolumeKg = 600m },
			new StrengthSetFacts { Exercise = "Pull Up", Category = "PULL_UP", Sets = 2, Reps = 10 },
			new StrengthSetFacts { Exercise = "Squat", Category = "SQUAT", Sets = 1, Reps = 5, MaxWeightKg = 25m, VolumeKg = 125m },
			new StrengthSetFacts { Exercise = "Unknown", Category = "UNKNOWN", Sets = 1, Reps = 1, VolumeKg = 10m },
		]);

		// Act
		var activity = ActivityList.Calculate(Monday, Monday, [session]).Activities.Single();

		// Assert
		(activity.Sets, activity.Reps, activity.TonnageKg).ShouldBe((7, 46, 735m));
		activity.Exercises.Select(e => e.Exercise).ShouldBe(["Squat", "Pull Up"]);
		(activity.Exercises[0].Sets, activity.Exercises[0].Reps, activity.Exercises[0].MaxWeightKg).ShouldBe((4, 35, 25m));
		activity.Exercises[1].MaxWeightKg.ShouldBeNull();
	}

	[Fact]
	public void CalculateShouldReportNoStrengthFieldsForAnActivityThatIsNotAStrengthSession()
	{
		// Arrange
		var swim = Facts(1, Monday, "lap_swimming", sets: [new StrengthSetFacts { Exercise = "Squat", Sets = 1, Reps = 1, VolumeKg = 10m }]);

		// Act
		var activity = ActivityList.Calculate(Monday, Monday, [swim]).Activities.Single();

		// Assert
		(activity.Sets, activity.Reps, activity.TonnageKg).ShouldBe((null, null, null));
		activity.Exercises.ShouldBeEmpty();
	}

	private static ActivityFacts Facts(long id, DateOnly date, string typeKey, string? workoutType = null, IReadOnlyList<StrengthSetFacts>? sets = null) => new()
	{
		ActivityId = id,
		StartTimeLocal = date.ToDateTime(new TimeOnly(7, 30)),
		Date = date,
		TypeKey = typeKey,
		WorkoutType = workoutType,
		HrSource = "unknown",
		Sets = sets ?? [],
	};
}
