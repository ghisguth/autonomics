using System;
using System.Collections.Generic;
using System.Linq;

using Autonomics.Analytics.Rollups;
using Autonomics.Models;

namespace Autonomics.Analytics.Activities;

/// <summary>The activity detail (docs/architecture/API.md §6): the list entry, the zones against the stored profile and, for a strength session, the working sets with the top set.</summary>
public static class ActivityDetail
{
	/// <summary>Builds the detail of one activity.</summary>
	/// <param name="facts">The stored activity, its zone profile and its FIT sets.</param>
	/// <returns>The detail; <see cref="ActivityDetailDto.StrengthExercises"/> is <see langword="null"/> unless the activity is a strength session with sets.</returns>
	public static ActivityDetailDto Calculate(ActivityDetailFacts facts)
	{
		ArgumentNullException.ThrowIfNull(facts);
		var activity = facts.Facts;
		var kind = ActivityKinds.Of(activity.TypeKey, activity.WorkoutType);
		return new ActivityDetailDto
		{
			Activity = ActivityList.Activity(activity),
			WorkoutRule = facts.WorkoutRule,
			WorkoutTypeOverridden = facts.WorkoutTypeOverridden,
			ZoneProfile = facts.ZoneProfile,
			Zones = Zones(activity, facts.ZoneProfile),
			StrengthExercises = kind == ActivityKind.Strength ? Exercises(facts.FitSets) : null,
		};
	}

	// The matrix rule (StrengthProgression.IsExercise): rest sets never reach here, the warm-up cardio and the noise entries do. Shared with the double-progression advisor (StrengthProgression).
	internal static bool IsWorking(FitSetFacts s) =>
		s.Category is { } category
		&& !string.Equals(category, "Cardio", StringComparison.OrdinalIgnoreCase)
		&& !string.Equals(category, "Unknown", StringComparison.OrdinalIgnoreCase)
		&& !string.Equals(s.Exercise, "Unknown", StringComparison.Ordinal);

	// The stored zones and the profile the session was projected with (decision C); the seconds exist only as a group.
	private static IReadOnlyList<ActivityZoneDto> Zones(ActivityFacts a, HrZoneProfileDto? profile)
	{
		if (profile is null || a.Z1S is not { } z1 || a.Z2S is not { } z2 || a.Z3S is not { } z3 || a.Z4S is not { } z4 || a.Z5S is not { } z5)
		{
			return [];
		}

		var floors = new[] { profile.Z1Floor, profile.Z2Floor, profile.Z3Floor, profile.Z4Floor, profile.Z5Floor };
		var seconds = new[] { z1, z2, z3, z4, z5 };
		var total = seconds.Sum();
		return
		[
			.. seconds.Select((second, i) => new ActivityZoneDto
			{
				Zone = i + 1,
				FloorBpm = floors[i],
				CeilingBpm = i == seconds.Length - 1 ? null : floors[i + 1] - 1,
				Minutes = Rounding.Round(second / 60m, 1),
				Percent = total == 0 ? null : Rounding.Round(second * 100m / total, 1),
			}),
		];
	}

	private static IReadOnlyList<ActivityStrengthExerciseDto>? Exercises(IReadOnlyList<FitSetFacts>? sets)
	{
		if (sets is null)
		{
			return null;
		}

		return
		[
			.. sets.Where(IsWorking).GroupBy(s => s.Exercise, StringComparer.Ordinal).Select(g => Exercise(g.Key, [.. g])),
		];
	}

	private static ActivityStrengthExerciseDto Exercise(string exercise, List<FitSetFacts> sets)
	{
		var top = TopIndex(sets);
		return new ActivityStrengthExerciseDto
		{
			Exercise = exercise,
			Sets =
			[
				.. sets.Select((s, i) => new ActivityStrengthSetDto
				{
					SetNumber = i + 1,
					Reps = s.Reps,
					WeightKg = s.WeightKg is { } weight && weight > 0m ? Rounding.Round(weight, 1) : null,
					DurationS = s.DurationS is { } duration ? Rounding.Round(duration, 1) : null,
					TopSet = i == top,
				}),
			],
		};
	}

	// Exactly one top set (decision D): the greatest weight, a weighted set beating a bodyweight one, then the most repetitions, then the earliest.
	private static int TopIndex(List<FitSetFacts> sets) =>
		sets
			.Select((s, index) => (Set: s, Index: index))
			.OrderByDescending(x => x.Set.WeightKg is > 0m)
			.ThenByDescending(x => x.Set.WeightKg is > 0m ? x.Set.WeightKg.Value : 0m)
			.ThenByDescending(x => x.Set.Reps ?? 0)
			.ThenBy(x => x.Index)
			.First()
			.Index;
}
