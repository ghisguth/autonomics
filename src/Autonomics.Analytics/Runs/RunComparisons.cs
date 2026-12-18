using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

using Autonomics.Analytics.Projections;
using Autonomics.Analytics.Rollups;
using Autonomics.Models;

namespace Autonomics.Analytics.Runs;

/// <summary>The like-for-like run tables of a range: runs grouped by workout type, first-to-latest deltas and an effort-matched verdict (docs/architecture/ANALYTICS.md §5).</summary>
public static class RunComparisons
{
	/// <summary>Below this many eligible sessions there is no comparison: two single sessions are not a like-for-like verdict.</summary>
	private const int MinimumSessions = 6;

	/// <summary>The change in seconds, bpm or breaths that counts as a real move.</summary>
	private const decimal Step = 2m;

	/// <summary>Computes the comparisons of an inclusive range; rows outside it, and rows without a workout type, are ignored.</summary>
	/// <param name="from">The first day.</param>
	/// <param name="to">The last day.</param>
	/// <param name="runs">The runs.</param>
	/// <param name="settings">The run-classification settings that grade planned-Z2 compliance; the defaults when null.</param>
	/// <returns>
	/// The groups of the workout types that have at least one run, in <see cref="WorkoutType"/> order. Long Z2 runs split per
	/// route (M4.67): the unrouted group first, then one group per route rule that has runs, in rule order; each route compares
	/// only with itself and its own elevation band.
	/// </returns>
	public static RunComparisonsResponse Calculate(DateOnly from, DateOnly to, IEnumerable<RunFacts> runs, RunClassificationSettings? settings = null)
	{
		ArgumentNullException.ThrowIfNull(runs);
		var classification = settings ?? new RunClassificationSettings();
		var typed = runs
			.Where(r => r.WorkoutType is not null && r.Date >= from && r.Date <= to)
			.Select(r => (Type: ParseType(r.WorkoutType!), Run: r))
			.ToList();
		var groups = Enum.GetValues<WorkoutType>()
			.SelectMany(type => RouteSplit(type, [.. typed.Where(t => t.Type == type).Select(t => t.Run).OrderBy(r => r.StartTimeLocal).ThenBy(r => r.ActivityId)], classification))
			.Where(g => g.Runs.Count > 0)
			.Select(g => Group(g.Type, g.Route, g.Runs, classification))
			.ToList();
		return new RunComparisonsResponse { From = from, To = to, TotalRuns = typed.Count, Groups = groups };
	}

	/// <summary>Judges the first-to-latest change of a group from its unrounded deltas; a null delta compares false.</summary>
	/// <param name="basis">What the group is judged on; <see cref="RunComparisonBasis.HeartRate"/> never judges.</param>
	/// <param name="avgPaceSPerKm">The change of the average pace in seconds per kilometre.</param>
	/// <param name="fastest1kS">The change of the fastest kilometre in seconds.</param>
	/// <param name="avgHrBpm">The change of the average heart rate.</param>
	/// <param name="maxHrBpm">The change of the maximum heart rate.</param>
	/// <param name="avgRespiration">The change of the average respiration rate.</param>
	/// <returns>The verdict of at least two sessions; <see cref="RunComparisonVerdict.InsufficientData"/> when the judging delta is missing or the basis is heart rate.</returns>
	public static RunComparisonVerdict Judge(RunComparisonBasis basis, decimal? avgPaceSPerKm, decimal? fastest1kS, decimal? avgHrBpm, decimal? maxHrBpm, decimal? avgRespiration) =>
		basis == RunComparisonBasis.Peak ? JudgePeak(fastest1kS, maxHrBpm) : basis == RunComparisonBasis.HeartRate ? RunComparisonVerdict.InsufficientData : JudgeSteadyState(avgPaceSPerKm, avgHrBpm, avgRespiration);

	/// <summary>Splits the runs of one type into the groups it compares: every type but long Z2 in a single unrouted group.</summary>
	/// <param name="type">The workout type.</param>
	/// <param name="runs">The runs of the type, oldest first.</param>
	/// <param name="settings">The run-classification settings that hold the route rules.</param>
	/// <returns>The unrouted group first, then one group per route rule that has runs, in rule order.</returns>
	private static IEnumerable<(WorkoutType Type, string? Route, List<RunFacts> Runs)> RouteSplit(WorkoutType type, List<RunFacts> runs, RunClassificationSettings settings)
	{
		if (type != WorkoutType.LongZ2 || settings.Routes.Count == 0)
		{
			yield return (type, null, runs);
			yield break;
		}

		var routes = settings.Routes;
		var matched = new List<RunFacts>[routes.Count];
		var unmatched = new List<RunFacts>();
		foreach (var run in runs)
		{
			var rule = -1;
			for (var i = 0; i < routes.Count; i++)
			{
				if (RunClassifier.NameMatches(run.Name, routes[i].NamePattern) && RunClassifier.InRange(run.ElevationGainM, routes[i].MinElevationGainM, routes[i].MaxElevationGainM))
				{
					rule = i;
					break;
				}
			}

			if (rule < 0)
			{
				unmatched.Add(run);
			}
			else
			{
				(matched[rule] ??= []).Add(run);
			}
		}

		yield return (type, null, unmatched);
		for (var i = 0; i < routes.Count; i++)
		{
			yield return (type, routes[i].Name, matched[i] ?? []);
		}
	}

	private static WorkoutType ParseType(string text) =>
		Enum.GetValues<WorkoutType>().Cast<WorkoutType?>().FirstOrDefault(t => string.Equals(RunClassifier.WireName(t!.Value), text, StringComparison.Ordinal))
		?? throw new InvalidOperationException($"Unknown activities.workout_type value '{text}'.");

	private static bool IsHard(WorkoutType type) => type is WorkoutType.Threshold or WorkoutType.Intervals or WorkoutType.Vo2Max or WorkoutType.Sprint;

	// The stored wire name, before parsing: the flag is about the session's heart rate source, not its comparison group.
	private static bool IsHardWorkout(string? workoutType) => workoutType is "intervals" or "threshold" or "vo2max";

	private static RunWorkoutGroupDto Group(WorkoutType type, string? route, List<RunFacts> runs, RunClassificationSettings classification)
	{
		// The treadmill's pace comes from the foot pod: the group is compared on heart rate alone and never gets a verdict.
		var basis = type == WorkoutType.Treadmill ? RunComparisonBasis.HeartRate : IsHard(type) ? RunComparisonBasis.Peak : RunComparisonBasis.SteadyState;
		var sessions = runs.Select(r => Session(r, type, classification)).ToList();

		// A planned-Z2 run over the coach's ceiling keeps its type but leaves the comparison: only compliant sessions are judged.
		var eligible = type == WorkoutType.LongZ2 && sessions.Any(s => s.Z2ComplianceFlag is not null)
			? [.. runs.Where((_, i) => sessions[i].Z2ComplianceFlag is null)]
			: runs;
		if (eligible.Count < MinimumSessions)
		{
			return new RunWorkoutGroupDto { WorkoutType = type, Route = route, Basis = basis, Sessions = sessions, Verdict = RunComparisonVerdict.InsufficientData };
		}

		var window = Math.Max(3, eligible.Count / 3);
		var first = eligible.Take(window).ToList();
		var last = eligible.Skip(eligible.Count - window).ToList();
		var exact = Exact.Of(first, last);
		var verdict = Judge(basis, exact);
		return new RunWorkoutGroupDto
		{
			WorkoutType = type,
			Route = route,
			Basis = basis,
			Sessions = sessions,
			Deltas = exact.Round(window, first, last, basis == RunComparisonBasis.HeartRate),
			Verdict = verdict,
			VerdictSummary = verdict == RunComparisonVerdict.InsufficientData ? null : Summarise(basis, exact, window, eligible.Count),
		};
	}

	private static RunComparisonSessionDto Session(RunFacts r, WorkoutType type, RunClassificationSettings classification) => new()
	{
		ActivityId = r.ActivityId,
		Date = r.Date,
		TypeKey = r.TypeKey,
		WorkoutRule = r.WorkoutRule,
		HrSource = r.HrSource,
		HrSourceFlagged = IsHardWorkout(r.WorkoutType) && r.HrSource == "optical",
		CadenceLockExcludedMin = Rounded(r.CadenceLockExcludedS is { } seconds ? seconds / 60m : null, 1),
		Z2ComplianceFlag = type == WorkoutType.LongZ2 ? Z2Flag(r, classification) : null,
		DistanceKm = Rounded(r.DistanceM / 1000m, 2),
		DurationS = Rounded(r.MovingS is > 0m ? r.MovingS : r.DurationS, 0),
		AvgPaceSPerKm = Rounded(Pace(r), 1),
		Fastest1kS = Rounded(r.Fastest1kS, 1),
		Fastest5kS = Rounded(r.Fastest5kS, 1),
		AvgHrBpm = r.AvgHrBpm,
		MaxHrBpm = r.MaxHrBpm,
		Z4Min = Rounded(r.Z4S / 60m, 1),
		AvgRespiration = Rounded(r.AvgRespiration, 1),
		AvgPowerW = r.AvgPowerW,
		WPerBpm = Rounded(r.WPerBpm, 2),
		DecouplingPercent = Rounded(r.DecouplingPercent, 2),
		TrainingLoad = Rounded(r.TrainingLoad, 1),
	};

	/// <summary>The planned-Z2 compliance flag of one long Z2 run, from the active thresholds; null when the run is compliant. A missing heart rate or Z4 never counts as a violation.</summary>
	private static string? Z2Flag(RunFacts r, RunClassificationSettings settings)
	{
		var parts = new List<string>(2);
		if (r.AvgHrBpm is { } hr && hr > settings.Z2MaxAvgHrBpm)
		{
			parts.Add(string.Create(CultureInfo.InvariantCulture, $"avg HR {hr} bpm (limit {settings.Z2MaxAvgHrBpm})"));
		}

		if (r.Z4S is { } z4)
		{
			var minutes = z4 / 60m;
			if (minutes > (decimal)settings.Z2MaxZ4Min)
			{
				// Ceiling to one decimal: rounding would let a flagged run display at exactly its limit and read compliant.
				var measured = (Math.Ceiling(minutes * 10m) / 10m).ToString("0.#", CultureInfo.InvariantCulture);
				parts.Add(string.Create(CultureInfo.InvariantCulture, $"Z4 {measured} min (limit {settings.Z2MaxZ4Min.ToString("0.##", CultureInfo.InvariantCulture)})"));
			}
		}

		return parts.Count == 0 ? null : "planned Z2, " + string.Join(", ", parts);
	}

	private static decimal? Pace(RunFacts r) => r.AvgSpeedMps is > 0m ? 1000m / r.AvgSpeedMps : r.DurationS is > 0m && r.DistanceM is > 0m ? r.DurationS * 1000m / r.DistanceM : null;

	private static decimal? Rounded(decimal? value, int decimals) => value is { } v ? Rounding.Round(v, decimals) : null;

	private static RunComparisonVerdict Judge(RunComparisonBasis basis, Exact d) => Judge(basis, d.AvgPaceSPerKm, d.Fastest1kS, d.AvgHrBpm, d.MaxHrBpm, d.AvgRespiration);

	private static RunComparisonVerdict JudgePeak(decimal? fastest1kS, decimal? maxHrBpm)
	{
		if (fastest1kS is not { } fastest)
		{
			return RunComparisonVerdict.InsufficientData;
		}

		if ((fastest <= -Step && !(maxHrBpm > Step)) || (Math.Abs(fastest) < Step && maxHrBpm <= -3m))
		{
			return RunComparisonVerdict.Improving;
		}

		return (fastest >= Step && !(maxHrBpm < -Step)) || (Math.Abs(fastest) < Step && maxHrBpm >= 3m) ? RunComparisonVerdict.Regressing : RunComparisonVerdict.Mixed;
	}

	private static RunComparisonVerdict JudgeSteadyState(decimal? avgPaceSPerKm, decimal? avgHrBpm, decimal? avgRespiration)
	{
		if (avgPaceSPerKm is not { } pace)
		{
			return RunComparisonVerdict.InsufficientData;
		}

		if ((pace < -Step && !(avgHrBpm > Step)) || (Math.Abs(pace) <= Step && avgHrBpm <= -Step))
		{
			return RunComparisonVerdict.Improving;
		}

		if (pace > Step && avgHrBpm < Step && (avgHrBpm <= -1m || avgRespiration <= -1m))
		{
			return RunComparisonVerdict.EasierAtSlowerPace;
		}

		return (pace > Step && avgHrBpm >= Step) || (Math.Abs(pace) <= Step && avgHrBpm >= 3m) ? RunComparisonVerdict.Regressing : RunComparisonVerdict.Mixed;
	}

	private static string Summarise(RunComparisonBasis basis, Exact d, int window, int count)
	{
		var parts = basis == RunComparisonBasis.Peak
			? new[] { Part("fastest 1 km", d.Fastest1kS, "s"), Part("max HR", d.MaxHrBpm, "bpm") }
			: [Part("pace", d.AvgPaceSPerKm, "s/km"), Part("avg HR", d.AvgHrBpm, "bpm"), Part("respiration", d.AvgRespiration, "brpm")];
		return $"{string.Join(", ", parts.OfType<string>())} (first {window} vs last {window} of {count})";
	}

	private static string? Part(string metric, decimal? delta, string unit) =>
		delta is { } v ? string.Create(CultureInfo.InvariantCulture, $"{metric} {Rounding.Round(v, 1):+0.0;-0.0;0.0} {unit}") : null;

	private static decimal? Median(IEnumerable<decimal?> values)
	{
		var sorted = values.OfType<decimal>().Order().ToList();
		if (sorted.Count == 0)
		{
			return null;
		}

		var middle = sorted.Count / 2;
		return sorted.Count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2m;
	}

	/// <summary>The unrounded deltas the verdict is judged on.</summary>
	private sealed record Exact(
		decimal? AvgPaceSPerKm,
		decimal? Fastest1kS,
		decimal? Fastest5kS,
		decimal? AvgHrBpm,
		decimal? MaxHrBpm,
		decimal? Z4Min,
		decimal? AvgRespiration,
		decimal? AvgPowerW,
		decimal? WPerBpm,
		decimal? TrainingLoad)
	{
		public static Exact Of(List<RunFacts> first, List<RunFacts> last) => new(
			Delta(first, last, Pace),
			Delta(first, last, r => r.Fastest1kS),
			Delta(first, last, r => r.Fastest5kS),
			Delta(first, last, r => r.AvgHrBpm),
			Delta(first, last, r => r.MaxHrBpm),
			Delta(first, last, r => r.Z4S / 60m),
			Delta(first, last, r => r.AvgRespiration),
			Delta(first, last, r => r.AvgPowerW),
			Delta(first, last, r => r.WPerBpm),
			Delta(first, last, r => r.TrainingLoad));

		public RunComparisonDeltaDto Round(int window, List<RunFacts> first, List<RunFacts> last, bool hidePace = false) => new()
		{
			WindowSize = window,
			FirstFrom = first[0].Date,
			FirstTo = first[^1].Date,
			LastFrom = last[0].Date,
			LastTo = last[^1].Date,
			AvgPaceSPerKm = hidePace ? null : Rounded(AvgPaceSPerKm, 1),
			Fastest1kS = hidePace ? null : Rounded(Fastest1kS, 1),
			Fastest5kS = hidePace ? null : Rounded(Fastest5kS, 1),
			AvgHrBpm = Rounded(AvgHrBpm, 1),
			MaxHrBpm = Rounded(MaxHrBpm, 1),
			Z4Min = Rounded(Z4Min, 1),
			AvgRespiration = Rounded(AvgRespiration, 1),
			AvgPowerW = Rounded(AvgPowerW, 1),
			WPerBpm = Rounded(WPerBpm, 2),
			TrainingLoad = Rounded(TrainingLoad, 1),
		};

		private static decimal? Delta(List<RunFacts> first, List<RunFacts> last, Func<RunFacts, decimal?> select) =>
			Median(last.Select(select)) - Median(first.Select(select));
	}
}
