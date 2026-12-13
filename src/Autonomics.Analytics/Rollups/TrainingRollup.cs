using System.Collections.Generic;
using System.Linq;

using Autonomics.Models;

namespace Autonomics.Analytics.Rollups;

/// <summary>The activity aggregates shared by the summary and the weekly rollups.</summary>
internal static class TrainingRollup
{
	/// <summary>Counts and sums a set of activities; an empty set is zeros, a missing distance or load is skipped.</summary>
	/// <param name="activities">The activities of one range or week.</param>
	/// <returns>The aggregates, rounded for output.</returns>
	public static WeeklyTrainingDto Of(IReadOnlyCollection<ActivityFacts> activities)
	{
		var runs = activities.Where(a => ActivityKinds.Of(a.TypeKey, a.WorkoutType) == ActivityKind.Run).ToList();
		var swims = activities.Where(a => ActivityKinds.Of(a.TypeKey, a.WorkoutType) == ActivityKind.Swim).ToList();
		return new WeeklyTrainingDto
		{
			RunSessions = runs.Count,
			RunDistanceKm = Rounding.Round(runs.Sum(a => a.DistanceM ?? 0m) / 1000m, 2),
			RunTimeS = Rounding.Round(runs.Sum(a => (a.MovingS is > 0m ? a.MovingS : a.DurationS) ?? 0m), 0),
			StrengthSessions = activities.Count(a => ActivityKinds.Of(a.TypeKey, a.WorkoutType) == ActivityKind.Strength),
			SwimSessions = swims.Count,
			SwimDistanceM = Rounding.Round(swims.Sum(a => a.DistanceM ?? 0m), 0),
			TotalLoad = Rounding.Round(activities.Sum(a => a.TrainingLoad ?? 0m), 1),
		};
	}
}
