using System;
using System.Collections.Generic;
using System.Linq;

using Autonomics.Analytics.Rollups;
using Autonomics.Analytics.Strength;
using Autonomics.Models;

namespace Autonomics.Analytics.Activities;

/// <summary>The activity list of a range: every activity with its kind and detail (docs/architecture/API.md §6). A missing value stays <see langword="null"/>, never 0.</summary>
public static class ActivityList
{
	/// <summary>Builds the list of an inclusive range; rows outside it are ignored.</summary>
	/// <param name="from">The first day.</param>
	/// <param name="to">The last day.</param>
	/// <param name="activities">The activities.</param>
	/// <returns>The response, activities oldest first by start time, then activity id.</returns>
	public static ActivitiesResponse Calculate(DateOnly from, DateOnly to, IEnumerable<ActivityFacts> activities)
	{
		ArgumentNullException.ThrowIfNull(activities);
		return new ActivitiesResponse
		{
			From = from,
			To = to,
			Activities = [.. activities
				.Where(a => a.Date >= from && a.Date <= to)
				.OrderBy(a => a.StartTimeLocal)
				.ThenBy(a => a.ActivityId)
				.Select(Activity)],
		};
	}

	private static ActivityDto Activity(ActivityFacts a)
	{
		var kind = ActivityKinds.Of(a.TypeKey, a.WorkoutType);
		var strength = kind == ActivityKind.Strength;
		return new ActivityDto
		{
			ActivityId = a.ActivityId,
			Date = a.Date,
			StartTimeLocal = a.StartTimeLocal,
			Kind = kind,
			TypeKey = a.TypeKey,
			WorkoutType = kind == ActivityKind.Run ? a.WorkoutType : null,
			DistanceM = Rounded(a.DistanceM, 0),
			DurationS = Rounded(a.DurationS, 0),
			MovingS = Rounded(a.MovingS, 0),
			AvgPaceSPerKm = Rounded(a.AvgSpeedMps is > 0m ? 1000m / a.AvgSpeedMps : null, 1),
			ElevationGainM = Rounded(a.ElevationGainM, 1),
			AvgHrBpm = a.AvgHrBpm,
			MaxHrBpm = a.MaxHrBpm,
			AvgPowerW = a.AvgPowerW,
			AvgRespiration = Rounded(a.AvgRespiration, 1),
			AerobicTe = Rounded(a.AerobicTe, 1),
			AnaerobicTe = Rounded(a.AnaerobicTe, 1),
			TrainingLoad = Rounded(a.TrainingLoad, 1),
			Fastest1kS = Rounded(a.Fastest1kS, 1),
			Fastest5kS = Rounded(a.Fastest5kS, 1),
			WPerBpm = Rounded(a.WPerBpm, 2),
			DecouplingPercent = Rounded(a.DecouplingPercent, 2),
			HrSource = a.HrSource,
			Z1Min = Rounded(a.Z1S / 60m, 1),
			Z2Min = Rounded(a.Z2S / 60m, 1),
			Z3Min = Rounded(a.Z3S / 60m, 1),
			Z4Min = Rounded(a.Z4S / 60m, 1),
			Z5Min = Rounded(a.Z5S / 60m, 1),
			Sets = strength ? StrengthProgression.SumOrNull(a.Sets.Select(e => e.Sets)) : null,
			Reps = strength ? StrengthProgression.SumOrNull(a.Sets.Select(e => e.Reps)) : null,
			TonnageKg = strength ? Rounded(StrengthProgression.PositiveSum(a.Sets), 1) : null,
			Exercises = strength ? Exercises(a.Sets) : [],
		};
	}

	/// <summary>One entry per exercise name in order of first appearance; the noise entries the progression ignores are skipped.</summary>
	private static List<ActivityExerciseDto> Exercises(IReadOnlyList<StrengthSetFacts> entries) =>
	[
		.. entries
			.Where(StrengthProgression.IsExercise)
			.GroupBy(e => e.Exercise, StringComparer.Ordinal)
			.Select(g =>
			{
				var weights = g.Select(e => e.MaxWeightKg).OfType<decimal>().Where(w => w > 0m).ToList();
				return new ActivityExerciseDto
				{
					Exercise = g.Key,
					Sets = StrengthProgression.SumOrNull(g.Select(e => e.Sets)),
					Reps = StrengthProgression.SumOrNull(g.Select(e => e.Reps)),
					MaxWeightKg = weights.Count == 0 ? null : Rounding.Round(weights.Max(), 1),
				};
			}),
	];

	private static decimal? Rounded(decimal? value, int decimals) => value is { } v ? Rounding.Round(v, decimals) : null;
}
