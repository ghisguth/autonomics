using System;
using System.Collections.Generic;
using System.Linq;

using Autonomics.Analytics.Rollups;
using Autonomics.Models;

namespace Autonomics.Analytics.Strength;

/// <summary>The strength progression of a range: cadence, tonnage and, per routine, an exercise by session max-weight matrix with outlier-safe deltas (docs/architecture/ANALYTICS.md §6).</summary>
public static class StrengthProgression
{
	/// <summary>The routine of a session without a name.</summary>
	private const string DefaultRoutine = "Strength";

	/// <summary>An outlier needs at least this many weighted sessions of the exercise.</summary>
	private const int OutlierFrom = 3;

	/// <summary>The MADs from the median beyond which a weight is a slip.</summary>
	private const decimal MadFactor = 3m;

	/// <summary>The spread floor as a share of the median; quantised gym weights often have a MAD of 0, which a bare MAD rule would turn into a flag on every step.</summary>
	private const decimal SpreadFloor = 0.35m;

	/// <summary>The share within which two candidates recur: a weight that repeats is progress, a slip.</summary>
	private const decimal RecurrenceTolerance = 0.10m;

	/// <summary>A candidate at or above this multiple of the median is a unit slip (lb/kg ~2.2, two dumbbells ~2.0) and keeps its flag even when it recurs.</summary>
	private const decimal HighCap = 1.8m;

	/// <summary>A candidate at or below this multiple of the median is a unit slip (kg/lb ~0.45, one dumbbell ~0.5) and keeps its flag even when it recurs.</summary>
	private const decimal LowCap = 0.55m;

	/// <summary>Computes the progression of an inclusive range; rows outside it and rows that are not strength sessions are ignored.</summary>
	/// <param name="from">The first day.</param>
	/// <param name="to">The last day.</param>
	/// <param name="sessions">The sessions.</param>
	/// <param name="targets">The weekly template whose strength target the range is judged against; the defaults when null.</param>
	/// <returns>The response; routines are sorted ordinally and a range without a session has none.</returns>
	public static StrengthResponse Calculate(DateOnly from, DateOnly to, IEnumerable<StrengthSessionFacts> sessions, TargetSettings? targets = null)
	{
		ArgumentNullException.ThrowIfNull(sessions);
		targets ??= new TargetSettings();
		var strength = sessions
			.Where(s => s.Date >= from && s.Date <= to && ActivityKinds.Of(s.TypeKey, s.WorkoutType) == ActivityKind.Strength)
			.OrderBy(s => s.StartTimeLocal)
			.ThenBy(s => s.ActivityId)
			.ToList();
		var routines = strength
			.GroupBy(RoutineName, StringComparer.Ordinal)
			.OrderBy(g => g.Key, StringComparer.Ordinal)
			.Select(g => Routine(g.Key, [.. g]))
			.ToList();
		var spanDays = strength.Count == 0 ? 0 : strength.Max(s => s.Date).DayNumber - strength.Min(s => s.Date).DayNumber + 1;
		var tonnages = strength.Select(Tonnage).OfType<decimal>().ToList();
		var weeks = (to.DayNumber - from.DayNumber + 1) / 7m;
		var plannedPerWeek = targets.PlannedStrengthSessionsPerWeek;
		var setCounts = strength.Select(s => SumOrNull(s.Sets.Select(e => e.Sets))).OfType<int>().ToList();
		var movingS = strength.Select(s => s.MovingS).OfType<decimal>().Where(m => m is > 0m).ToList();
		return new StrengthResponse
		{
			From = from,
			To = to,
			Sessions = strength.Count,
			SpanDays = spanDays,
			SessionsPerWeek = strength.Count == 0 ? null : Rounding.Round(strength.Count / weeks, 1),
			PlannedSessionsPerWeek = plannedPerWeek,
			PlannedSessions = Rounding.Round(weeks * plannedPerWeek, 1),
			CompliancePercent = plannedPerWeek == 0 ? null : Rounding.Round(strength.Count * 100m / (weeks * plannedPerWeek), 1),
			TotalTonnageKg = tonnages.Count == 0 ? null : Rounding.Round(tonnages.Sum(), 1),
			SetsPerWeek = setCounts.Count == 0 ? null : Rounding.Round(setCounts.Sum() / weeks, 1),
			WorkMinutesPerWeek = movingS.Count == 0 ? null : Rounding.Round(movingS.Sum() / 60m / weeks, 1),
			Routines = routines,
		};
	}

	internal static int? SumOrNull(IEnumerable<int?> counts)
	{
		var present = counts.OfType<int>().ToList();
		return present.Count == 0 ? null : present.Sum();
	}

	internal static decimal? PositiveSum(IEnumerable<StrengthSetFacts> entries)
	{
		var volumes = entries.Select(e => e.VolumeKg).OfType<decimal>().Where(v => v > 0m).ToList();
		return volumes.Count == 0 ? null : volumes.Sum();
	}

	internal static bool IsExercise(StrengthSetFacts e) =>
		!string.Equals(e.Exercise, "Unknown", StringComparison.Ordinal)
		&& !string.Equals(e.Category, "UNKNOWN", StringComparison.OrdinalIgnoreCase)
		&& !string.Equals(e.Category, "CARDIO", StringComparison.OrdinalIgnoreCase)
		&& !string.Equals(e.Category, "REST", StringComparison.OrdinalIgnoreCase);

	private static string RoutineName(StrengthSessionFacts s) => string.IsNullOrWhiteSpace(s.Name) ? DefaultRoutine : s.Name.Trim();

	private static StrengthRoutineDto Routine(string name, List<StrengthSessionFacts> sessions) => new()
	{
		Routine = name,
		Sessions = [.. sessions.Select(Session)],
		Exercises = [.. sessions
			.SelectMany(s => s.Sets.Where(IsExercise).Select(e => e.Exercise))
			.Distinct(StringComparer.Ordinal)
			.Order(StringComparer.Ordinal)
			.Select(exercise => Exercise(exercise, sessions))],
	};

	private static StrengthSessionDto Session(StrengthSessionFacts s)
	{
		return new StrengthSessionDto
		{
			ActivityId = s.ActivityId,
			Date = s.Date,
			DurationS = Rounded(s.DurationS, 0),
			MovingS = Rounded(s.MovingS, 0),
			Sets = SumOrNull(s.Sets.Select(e => e.Sets)),
			Reps = SumOrNull(s.Sets.Select(e => e.Reps)),
			TonnageKg = Rounded(Tonnage(s), 1),
			AvgHrBpm = s.AvgHrBpm,
			MaxHrBpm = s.MaxHrBpm,
			AnaerobicTe = Rounded(s.AnaerobicTe, 1),
			TrainingLoad = Rounded(s.TrainingLoad, 1),
		};
	}

	/// <summary>The tonnage over every stored entry, the noise categories included; null without a positive volume.</summary>
	private static decimal? Tonnage(StrengthSessionFacts s) => PositiveSum(s.Sets);

	private static StrengthExerciseDto Exercise(string exercise, List<StrengthSessionFacts> sessions)
	{
		var raw = sessions.Select(s => Cell(s, exercise)).ToList();
		var outliers = Outliers([.. raw.Select(r => r.Weight)]);
		var clean = raw.Where((r, i) => r.Weight is not null && !outliers[i]).Select(r => r.Weight!.Value).ToList();
		decimal? first = null;
		decimal? last = null;
		decimal? delta = null;
		if (clean.Count >= 2)
		{
			var k = Math.Max(1, clean.Count / 3);
			var firstMedian = Median(clean.Take(k));
			var lastMedian = Median(clean.Skip(clean.Count - k));
			(first, last, delta) = (Rounded(firstMedian, 1), Rounded(lastMedian, 1), Rounded(lastMedian - firstMedian, 1));
		}

		return new StrengthExerciseDto
		{
			Exercise = exercise,
			Cells = [.. raw.Select((r, i) => new StrengthCellDto { ActivityId = r.ActivityId, Performed = r.Performed, Sets = r.Sets, Reps = r.Reps, MaxWeightKg = Rounded(r.Weight, 1), VolumeKg = Rounded(r.Volume, 1), Outlier = outliers[i] })],
			FirstThirdKg = first,
			LastThirdKg = last,
			DeltaKg = delta,
		};
	}

	private static (long ActivityId, bool Performed, decimal? Weight, decimal? Volume, int? Sets, int? Reps) Cell(StrengthSessionFacts session, string exercise)
	{
		var entries = session.Sets.Where(e => IsExercise(e) && string.Equals(e.Exercise, exercise, StringComparison.Ordinal)).ToList();
		var weights = entries.Select(e => e.MaxWeightKg).OfType<decimal>().Where(w => w > 0m).ToList();
		return (session.ActivityId, entries.Count > 0, weights.Count == 0 ? null : weights.Max(), PositiveSum(entries), SumOrNull(entries.Select(e => e.Sets)), SumOrNull(entries.Select(e => e.Reps)));
	}

	/// <summary>Flags the weighted cells farther from the median than the larger of three MADs and the spread floor, when there are at least three, then un-flags a candidate when another uncapped candidate of the series is within 10 % of it: a sustained step-up is progress. A candidate at 1.8x the median or more, or 0.55x the median or less (lb/kg, one vs two dumbbells), keeps its flag and cannot rescue a neighbour.</summary>
	private static bool[] Outliers(decimal?[] weights)
	{
		var flags = new bool[weights.Length];
		var values = weights.OfType<decimal>().ToList();
		if (values.Count < OutlierFrom)
		{
			return flags;
		}

		var median = Median(values);
		var mad = Median(values.Select(v => Math.Abs(v - median)));
		var bound = Math.Max(MadFactor * mad, SpreadFloor * median);
		for (var i = 0; i < weights.Length; i++)
		{
			flags[i] = weights[i] is { } w && Math.Abs(w - median) > bound;
		}

		var recurring = new List<int>();
		for (var i = 0; i < weights.Length; i++)
		{
			if (!flags[i] || weights[i] is not { } w || IsCapped(w, median))
			{
				continue;
			}

			for (var j = i + 1; j < weights.Length; j++)
			{
				if (!flags[j] || weights[j] is not { } other || IsCapped(other, median))
				{
					continue;
				}

				if (Math.Abs(w - other) <= RecurrenceTolerance * Math.Max(w, other))
				{
					recurring.Add(i);
					recurring.Add(j);
				}
			}
		}

		foreach (var i in recurring)
		{
			flags[i] = false;
		}

		return flags;
	}

	/// <summary>A candidate at a unit-slip factor against the median: at least 1.8x (lb/kg, two dumbbells) or at most 0.55x (kg/lb, one dumbbell).</summary>
	private static bool IsCapped(decimal weight, decimal median) => weight >= HighCap * median || weight <= LowCap * median;

	private static decimal Median(IEnumerable<decimal> values)
	{
		var sorted = values.Order().ToList();
		var middle = sorted.Count / 2;
		return sorted.Count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2m;
	}

	private static decimal? Rounded(decimal? value, int decimals) => value is { } v ? Rounding.Round(v, decimals) : null;
}
