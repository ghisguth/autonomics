using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

using Autonomics.Analytics;
using Autonomics.Models;

namespace Autonomics.Controllers;

/// <summary>The rules behind the 400 answers of the Settings API (docs/architecture/API.md §6); each returns field to messages.</summary>
internal static class SettingsValidator
{
	/// <summary>The most data signals the Readiness Throttle has.</summary>
	internal const int SignalCount = 3;

	private const int MinBaselineDays = 7;
	private const int MaxBaselineDays = 365;
	private const int MaxBaselineGapDays = 365;
	private const int LeastBaselineValues = 2;
	private const double MaxSdMultiplier = 5;
	private const double MinShortSleepHours = 2;
	private const double MaxShortSleepHours = 10;
	private const int MaxShortSleepNights = 7;
	private const int MaxHrvFallingDays = 30;
	private const double MinIntervalsFloorMs = 1;
	private const double MaxIntervalsFloorMs = 300;
	private const double MaxTargetKg = 1000;
	private const int MinCadenceLockHrBpm = 100;
	private const int MaxCadenceLockHrBpm = 250;
	private const int MinCadenceLockPaceSPerKm = 180;
	private const int MaxCadenceLockPaceSPerKm = 900;
	private const int MinZ2MaxAvgHrBpm = 80;
	private const int MaxZ2MaxAvgHrBpm = 220;
	private const double MaxZ2MaxZ4Min = 120;
	private const int MaxWeeklyTemplateCount = 7;
	private const int MinStrengthReps = 1;
	private const int MaxStrengthReps = 100;
	private const decimal MaxStrengthIncrementKg = 100m;
	private const int MaxBlockNameLength = 80;
	private const int MaxWaveWeekCount = 52;
	private const int FirstYear = 1900;
	private const int LastYear = 2200;

	/// <summary>How long a rule's <c>namePattern</c> may take to match before it counts as broken.</summary>
	private static readonly TimeSpan PatternTimeout = TimeSpan.FromMilliseconds(100);

	internal static Dictionary<string, string[]> Validate(SettingsDto settings)
	{
		var errors = new Errors();
		ValidateThrottle(settings.Throttle, errors);

		ValidateTargets(settings.Targets, errors);

		ValidateStrength(settings.Strength, errors);

		ValidateTrainingCalendar(settings.TrainingCalendar, errors);

		var rules = settings.RunClassification.Rules;
		var seen = new HashSet<string>(StringComparer.Ordinal);
		for (var i = 0; i < rules.Count; i++)
		{
			ValidateRule(rules[i], $"runClassification.rules[{i}]", seen, errors);
		}

		var routes = settings.RunClassification.Routes;
		var routeNames = new HashSet<string>(StringComparer.Ordinal);
		for (var i = 0; i < routes.Count; i++)
		{
			ValidateRoute(routes[i], $"runClassification.routes[{i}]", routeNames, errors);
		}

		if (settings.RunClassification.CadenceLockHrBpm is < MinCadenceLockHrBpm or > MaxCadenceLockHrBpm)
		{
			errors.Add("runClassification.cadenceLockHrBpm", $"Must be between {MinCadenceLockHrBpm} and {MaxCadenceLockHrBpm}.");
		}

		if (settings.RunClassification.CadenceLockPaceSPerKm is < MinCadenceLockPaceSPerKm or > MaxCadenceLockPaceSPerKm)
		{
			errors.Add("runClassification.cadenceLockPaceSPerKm", $"Must be between {MinCadenceLockPaceSPerKm} and {MaxCadenceLockPaceSPerKm}.");
		}

		if (settings.RunClassification.Z2MaxAvgHrBpm is < MinZ2MaxAvgHrBpm or > MaxZ2MaxAvgHrBpm)
		{
			errors.Add("runClassification.z2MaxAvgHrBpm", $"Must be between {MinZ2MaxAvgHrBpm} and {MaxZ2MaxAvgHrBpm}.");
		}

		// Written so that NaN fails too.
		if (settings.RunClassification.Z2MaxZ4Min is not (>= 0 and <= MaxZ2MaxZ4Min))
		{
			errors.Add("runClassification.z2MaxZ4Min", $"Must be between 0 and {MaxZ2MaxZ4Min}.");
		}

		return errors.ToDictionary();
	}

	/// <summary>Checks a new profile and resolves its floors.</summary>
	/// <param name="request">The request body.</param>
	/// <param name="floors">The five floors when the request is valid.</param>
	/// <returns>The errors; empty when valid.</returns>
	internal static Dictionary<string, string[]> Validate(NewHrZoneProfile request, out int[] floors)
	{
		var errors = new Errors();
		floors = [];

		// Binding refuses a number and an unknown name, so this guards a method constructed in code outside the enum.
		if (!Enum.IsDefined(request.Method))
		{
			errors.Add("method", "Must be percentMax, hrr or garmin.");
			return errors.ToDictionary();
		}

		if (request.MaxHrBpm <= 0)
		{
			errors.Add("maxHrBpm", "Must be positive.");
		}

		if (request.RestingHrBpm <= 0 || request.RestingHrBpm >= request.MaxHrBpm)
		{
			errors.Add("restingHrBpm", "Must be positive and below maxHrBpm.");
		}

		int?[] given = [request.Z1Floor, request.Z2Floor, request.Z3Floor, request.Z4Floor, request.Z5Floor];
		var givenCount = given.Count(f => f is not null);
		if (givenCount is not (0 or HrZones.ZoneCount))
		{
			errors.Add("z1Floor", "Give all five floors or none.");
		}
		else if (givenCount == 0 && request.Method == HrZoneMethod.Garmin)
		{
			errors.Add("z1Floor", "Method garmin needs all five floors.");
		}

		if (errors.Any)
		{
			return errors.ToDictionary();
		}

		floors = givenCount == HrZones.ZoneCount ? [.. given.Select(f => f!.Value)] : [.. HrZones.Floors(request.Method, request.MaxHrBpm, request.RestingHrBpm)];
		var ascending = floors[0] > 0 && floors.Zip(floors.Skip(1), (low, high) => low < high).All(ok => ok);
		if (!ascending || floors[^1] > request.MaxHrBpm)
		{
			errors.Add("z1Floor", "Floors must be positive, strictly ascending and not above maxHrBpm.");
		}

		return errors.ToDictionary();
	}

	private static void ValidateStrength(StrengthSettings strength, Errors errors)
	{
		var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		for (var i = 0; i < strength.Exercises.Count; i++)
		{
			var exercise = strength.Exercises[i];
			var path = $"strength.exercises[{i}]";
			if (exercise is null)
			{
				errors.Add(path, "Must not be null.");
				continue;
			}

			if (string.IsNullOrWhiteSpace(exercise.Exercise))
			{
				errors.Add($"{path}.exercise", "Must not be empty.");
			}
			else if (!seen.Add(exercise.Exercise.Trim()))
			{
				errors.Add($"{path}.exercise", $"'{exercise.Exercise.Trim()}' is used by more than one exercise.");
			}

			if (exercise.MinReps is < MinStrengthReps or > MaxStrengthReps)
			{
				errors.Add($"{path}.minReps", $"Must be between {MinStrengthReps} and {MaxStrengthReps}.");
			}

			if (exercise.MaxReps is < MinStrengthReps or > MaxStrengthReps)
			{
				errors.Add($"{path}.maxReps", $"Must be between {MinStrengthReps} and {MaxStrengthReps}.");
			}
			else if (exercise.MinReps is >= MinStrengthReps and <= MaxStrengthReps && exercise.MinReps > exercise.MaxReps)
			{
				errors.Add($"{path}.minReps", "Must not be above maxReps.");
			}

			// Written so that NaN fails too.
			if (exercise.IncrementKg is { } increment && increment is not (> 0 and <= MaxStrengthIncrementKg))
			{
				errors.Add($"{path}.incrementKg", $"Must be above 0 and at most {MaxStrengthIncrementKg}.");
			}
		}
	}

	private static void ValidateTrainingCalendar(TrainingCalendarSettings calendar, Errors errors)
	{
		var blocks = calendar.Blocks;
		for (var i = 0; i < blocks.Count; i++)
		{
			var block = blocks[i];
			var path = $"trainingCalendar.blocks[{i}]";
			if (block is null)
			{
				errors.Add(path, "Must not be null.");
				continue;
			}

			if (string.IsNullOrWhiteSpace(block.Name))
			{
				errors.Add($"{path}.name", "Must not be empty.");
			}
			else if (block.Name.Trim().Length > MaxBlockNameLength)
			{
				errors.Add($"{path}.name", $"Must be at most {MaxBlockNameLength} characters.");
			}

			CheckBlockYear(block.StartDate, $"{path}.startDate", errors);
			CheckBlockYear(block.EndDate, $"{path}.endDate", errors);

			// A refused date is not compared against the others, so one bad value never hides another.
			if (InBounds(block.StartDate) && InBounds(block.EndDate) && block.EndDate < block.StartDate)
			{
				errors.Add($"{path}.endDate", "Must not be before startDate.");
			}

			if (block.RetestDate is { } retest)
			{
				if (!InBounds(retest))
				{
					errors.Add($"{path}.retestDate", $"Must be between {FirstYear} and {LastYear}.");
				}
				else if (retest < block.StartDate || retest > block.EndDate)
				{
					errors.Add($"{path}.retestDate", "Must lie inside the block.");
				}
			}

			// Binding refuses an unknown name, so the guard is for a week constructed in code outside the enum.
			var wave = block.WaveWeeks;
			if (wave is { Count: 0 })
			{
				errors.Add($"{path}.waveWeeks", "Give at least one week type or none.");
			}
			else if (wave is { Count: > MaxWaveWeekCount })
			{
				errors.Add($"{path}.waveWeeks", $"Must have at most {MaxWaveWeekCount} entries.");
			}
			else if (wave is not null && wave.Any(week => !Enum.IsDefined(week)))
			{
				errors.Add($"{path}.waveWeeks", "Is not a known week type.");
			}
		}

		// Overlap is judged between the blocks whose range is whole; a refused range never overlaps.
		var ranged = blocks.Select((block, i) => (Index: i, Block: block))
			.Where(entry => entry.Block is not null && InBounds(entry.Block.StartDate) && InBounds(entry.Block.EndDate) && entry.Block.EndDate >= entry.Block.StartDate)
			.OrderBy(entry => entry.Block!.StartDate)
			.ToList();
		DateOnly latestEnd = default;
		var first = true;
		foreach (var (index, block) in ranged)
		{
			if (!first && block.StartDate <= latestEnd)
			{
				errors.Add($"trainingCalendar.blocks[{index}].startDate", "Must not overlap an earlier block.");
			}

			latestEnd = latestEnd < block.EndDate ? block.EndDate : latestEnd;
			first = false;
		}
	}

	private static void CheckBlockYear(DateOnly date, string field, Errors errors)
	{
		if (!InBounds(date))
		{
			errors.Add(field, $"Must be between {FirstYear} and {LastYear}.");
		}
	}

	private static bool InBounds(DateOnly date) => date.Year is >= FirstYear and <= LastYear;

	private static void ValidateThrottle(ThrottleSettings throttle, Errors errors)
	{
		if (throttle.MinimumSignals is < 1 or > SignalCount)
		{
			errors.Add("throttle.minimumSignals", $"Must be between 1 and {SignalCount}.");
		}

		if (throttle.BaselineDays is < MinBaselineDays or > MaxBaselineDays)
		{
			errors.Add("throttle.baselineDays", $"Must be between {MinBaselineDays} and {MaxBaselineDays}.");
		}

		if (throttle.BaselineGapDays is < 0 or > MaxBaselineGapDays)
		{
			errors.Add("throttle.baselineGapDays", $"Must be between 0 and {MaxBaselineGapDays}.");
		}

		CheckExcludedTags(throttle.BaselineExcludedTags, errors);

		// A window that cannot fit in the baseline is checked against the baseline as given, so one bad value never hides another.
		var baseline = throttle.BaselineDays;
		CheckWindow(throttle.MinimumBaselineDays, LeastBaselineValues, baseline, "minimumBaselineDays", errors);
		CheckWindow(throttle.HrvAverageDays, 1, baseline, "hrvAverageDays", errors);
		CheckWindow(throttle.HrvStatusDays, 1, baseline, "hrvStatusDays", errors);
		CheckWindow(throttle.HrvStatusMinimumDays, 1, throttle.HrvStatusDays, "hrvStatusMinimumDays", errors);
		CheckWindow(throttle.SleepAverageDays, 1, baseline, "sleepAverageDays", errors);
		CheckWindow(throttle.ReadinessAverageDays, 1, baseline, "readinessAverageDays", errors);
		CheckWindow(throttle.HrvFallingDays, 1, MaxHrvFallingDays, "hrvFallingDays", errors);

		if (throttle.HrvSdMultiplier is not (>= 0 and <= MaxSdMultiplier))
		{
			errors.Add("throttle.hrvSdMultiplier", $"Must be between 0 and {MaxSdMultiplier}.");
		}

		if (throttle.HrvFallingSdMultiplier is not (>= 0 and <= MaxSdMultiplier))
		{
			errors.Add("throttle.hrvFallingSdMultiplier", $"Must be between 0 and {MaxSdMultiplier}.");
		}

		// The interval floor is optional: null keeps intervals cleared, a set floor holds them (1 to 300 ms).
		if (throttle.HrvIntervalsFloorMs is { } floor && (floor < MinIntervalsFloorMs || floor > MaxIntervalsFloorMs))
		{
			errors.Add("throttle.hrvIntervalsFloorMs", $"Must be between {MinIntervalsFloorMs} and {MaxIntervalsFloorMs}.");
		}

		CheckPercentile(throttle.SleepFloorPercentile, "sleepFloorPercentile", errors);
		CheckPercentile(throttle.ReadinessFloorPercentile, "readinessFloorPercentile", errors);

		if (throttle.ShortSleepHours is not (>= MinShortSleepHours and <= MaxShortSleepHours))
		{
			errors.Add("throttle.shortSleepHours", $"Must be between {MinShortSleepHours} and {MaxShortSleepHours}.");
		}

		CheckWindow(throttle.ShortSleepNights, 1, MaxShortSleepNights, "shortSleepNights", errors);
	}

	private static void CheckWindow(int days, int least, int most, string field, Errors errors)
	{
		if (days < least || days > most)
		{
			errors.Add($"throttle.{field}", $"Must be between {least} and {most}.");
		}
	}

	private static void CheckPercentile(double percentile, string field, Errors errors)
	{
		// Written so that NaN fails too.
		if (percentile is not (> 0 and < 100))
		{
			errors.Add($"throttle.{field}", "Must be above 0 and below 100.");
		}
	}

	private static void ValidateTargets(TargetSettings targets, Errors errors)
	{
		CheckTarget(targets.WeightMinKg, "weightMinKg", errors);
		CheckTarget(targets.WeightMaxKg, "weightMaxKg", errors);
		CheckTarget(targets.LeanMassFloorKg, "leanMassFloorKg", errors);
		if (targets.WeightMinKg > targets.WeightMaxKg)
		{
			errors.Add("targets.weightMinKg", "Must not be above weightMaxKg.");
		}

		// The band's lower edge is weightMinKg, or weightMaxKg when only it is set; a refused value is not compared.
		var lowEdge = targets.WeightMinKg ?? targets.WeightMaxKg;
		if (IsTarget(targets.LeanMassFloorKg) && IsTarget(lowEdge) && targets.LeanMassFloorKg >= lowEdge)
		{
			errors.Add("targets.leanMassFloorKg", "Must be below the weight band.");
		}

		CheckWeeklyCount(targets.PlannedQualityRunsPerWeek, "plannedQualityRunsPerWeek", errors);
		CheckWeeklyCount(targets.PlannedLongRunsPerWeek, "plannedLongRunsPerWeek", errors);
		CheckWeeklyCount(targets.PlannedStrengthSessionsMin, "plannedStrengthSessionsMin", errors);
		CheckWeeklyCount(targets.PlannedStrengthSessionsPerWeek, "plannedStrengthSessionsPerWeek", errors);

		// The minimum is only compared when both counts are in range; a refused value is not compared.
		if (targets.PlannedStrengthSessionsPerWeek is >= 0 and <= MaxWeeklyTemplateCount
			&& targets.PlannedStrengthSessionsMin is >= 0 and <= MaxWeeklyTemplateCount
			&& targets.PlannedStrengthSessionsPerWeek < targets.PlannedStrengthSessionsMin)
		{
			errors.Add("targets.plannedStrengthSessionsPerWeek", $"Must be at least plannedStrengthSessionsMin ({targets.PlannedStrengthSessionsMin}).");
		}
	}

	private static void CheckWeeklyCount(int value, string field, Errors errors)
	{
		if (value is < 0 or > MaxWeeklyTemplateCount)
		{
			errors.Add($"targets.{field}", $"Must be between 0 and {MaxWeeklyTemplateCount}.");
		}
	}

	private static void CheckTarget(double? kg, string field, Errors errors)
	{
		// Written so that NaN fails too; above MaxTargetKg the goal tracker's decimal conversion could overflow.
		if (kg is not null && !IsTarget(kg))
		{
			errors.Add($"targets.{field}", $"Must be above 0 and at most {MaxTargetKg}.");
		}
	}

	private static bool IsTarget(double? kg) => kg is > 0 and <= MaxTargetKg;

	// Model binding refuses an explicit JSON null for BaselineExcludedTags ("The BaselineExcludedTags field is
	// required.") before the validator runs, so the list is never null here.
	private static void CheckExcludedTags(IReadOnlyList<DayTag> tags, Errors errors)
	{
		// Binding refuses a number and an unknown name, so this guards a tag constructed in code outside the enum.
		if (tags.Any(tag => !Enum.IsDefined(tag)))
		{
			errors.Add("throttle.baselineExcludedTags", DayTagNames.MustListOnlyMessage);
		}
		else if (tags.Distinct().Count() != tags.Count)
		{
			errors.Add("throttle.baselineExcludedTags", "Must not list a tag twice.");
		}
	}

	private static void ValidateRule(RunClassificationRule? rule, string path, HashSet<string> seen, Errors errors)
	{
		if (rule is null)
		{
			errors.Add(path, "Must not be null.");
			return;
		}

		if (!Enum.IsDefined(rule.WorkoutType))
		{
			errors.Add($"{path}.workoutType", "Is not a known workout type.");
		}

		if (string.IsNullOrWhiteSpace(rule.Name))
		{
			errors.Add($"{path}.name", "Must not be empty.");
		}
		else if (!seen.Add(rule.Name))
		{
			errors.Add($"{path}.name", $"'{rule.Name}' is used by more than one rule.");
		}

		CheckRange(rule.MinDistanceM, rule.MaxDistanceM, $"{path}.minDistanceM", errors);
		CheckRange(rule.MinDurationS, rule.MaxDurationS, $"{path}.minDurationS", errors);
		CheckRange(rule.MinElevationGainMPerKm, rule.MaxElevationGainMPerKm, $"{path}.minElevationGainMPerKm", errors);

		if (rule.Zone is < 1 or > HrZones.ZoneCount)
		{
			errors.Add($"{path}.zone", "Must be between 1 and 5.");
		}

		if ((rule.Zone is null) != (rule.MinZoneS is null))
		{
			errors.Add($"{path}.minZoneS", "zone and minZoneS go together.");
		}

		if (rule.NamePattern is not null && !Compiles(rule.NamePattern))
		{
			errors.Add($"{path}.namePattern", "Is not a valid regular expression.");
		}
	}

	private static void ValidateRoute(RunRouteRule? route, string path, HashSet<string> seen, Errors errors)
	{
		if (route is null)
		{
			errors.Add(path, "Must not be null.");
			return;
		}

		if (string.IsNullOrWhiteSpace(route.Name))
		{
			errors.Add($"{path}.name", "Must not be empty.");
		}
		else if (!seen.Add(route.Name))
		{
			errors.Add($"{path}.name", $"'{route.Name}' is used by more than one rule.");
		}

		CheckRange(route.MinElevationGainM, route.MaxElevationGainM, $"{path}.minElevationGainM", errors);

		if (route.NamePattern is not null && !Compiles(route.NamePattern))
		{
			errors.Add($"{path}.namePattern", "Is not a valid regular expression.");
		}
	}

	private static void CheckRange(double? min, double? max, string field, Errors errors)
	{
		if (min > max)
		{
			errors.Add(field, "Must not be above its maximum.");
		}
	}

	private static bool Compiles(string pattern)
	{
		try
		{
			// Reason: the pattern is only compiled to prove it is valid, never matched here, and the single signed-in user is its author.
#pragma warning disable CA3012
			_ = new Regex(pattern, RegexOptions.None, PatternTimeout);
#pragma warning restore CA3012
			return true;
		}
		catch (ArgumentException)
		{
			return false;
		}
	}

	private sealed class Errors
	{
		private readonly Dictionary<string, List<string>> _byField = [];

		internal bool Any => _byField.Count > 0;

		internal void Add(string field, string message)
		{
			if (!_byField.TryGetValue(field, out var list))
			{
				list = [];
				_byField[field] = list;
			}

			list.Add(message);
		}

		internal Dictionary<string, string[]> ToDictionary() => _byField.ToDictionary(pair => pair.Key, pair => pair.Value.ToArray(), StringComparer.Ordinal);
	}
}
