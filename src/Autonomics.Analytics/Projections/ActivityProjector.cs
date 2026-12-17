using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

using Autonomics.Models;

namespace Autonomics.Analytics.Projections;

/// <summary>
/// Projects one raw activity into an <c>activities</c> row and its <c>strength_sets</c> rows (ANALYTICS.md §3). Pure and versioned: the
/// same inputs always give the same rows, and a change of any rule here raises <see cref="Version"/>.
/// </summary>
public static class ActivityProjector
{
	/// <summary>The projector version stored in <c>activities.projector_version</c> and <c>strength_sets.projector_version</c>.</summary>
	public const int Version = 4;

	private const decimal GramsPerKilogram = 1000m;
	private const string UnknownExercise = "UNKNOWN";

	/// <summary>Projects a raw activity.</summary>
	/// <param name="input">The raw activity.</param>
	/// <returns>The activity row with its strength sets.</returns>
	/// <exception cref="JsonException">The meta is not valid JSON (Postgres <c>jsonb</c> never holds such a value).</exception>
	public static ActivityRow Project(ActivityInput input)
	{
		ArgumentNullException.ThrowIfNull(input);
		var meta = JsonElement.Parse(input.Meta);
		var fit = input.Fit;
		var avgHrMeta = JsonPath.Number(JsonPath.Find(meta, "averageHR"));
		var avgPowerMeta = JsonPath.Number(JsonPath.Find(meta, "avgPower"));
		var typeKey = JsonPath.Text(JsonPath.Find(meta, "activityType", "typeKey"));
		var name = JsonPath.Text(JsonPath.Find(meta, "activityName"));
		var distance = Number(meta, "distance");
		var duration = Number(meta, "duration");
		var elevationGain = Number(meta, "elevationGain");
		var isTreadmill = typeKey == "treadmill_running" || fit?.IsTreadmill == true;
		var isRun = IsRun(meta, typeKey);
		var classification = RunClassifier.Classify(
			new RunFacts
			{
				IsRun = isRun,
				TypeKey = typeKey,
				IsTreadmill = isTreadmill,
				Name = name,
				DistanceM = distance,
				DurationS = duration,
				ElevationGainM = elevationGain,
				Zones = fit is null ? null : [fit.Z1S, fit.Z2S, fit.Z3S, fit.Z4S, fit.Z5S],
				StructuredWorkout = JsonPath.Find(meta, "workoutId") is { ValueKind: not JsonValueKind.Null },
			},
			input.Rules);

		// A manual override (activity_workout_overrides) wins over the rules and the treadmill check on a run; a non-run ignores it.
		var workoutType = classification.Type;
		var workoutRule = classification.Rule;

		// The extraction keeps the treadmill's decoupling (an override of a mislabelled run restores it); the projection hides it on a treadmill.
		var decoupling = isTreadmill ? null : fit?.DecouplingPercent;
		if (isRun && input.WorkoutTypeOverride is { } overrideType)
		{
			workoutType = overrideType;
			workoutRule = RunClassifier.ManualOverrideRule;
			decoupling = overrideType == WorkoutType.Treadmill ? null : fit?.DecouplingPercent;
		}

		return new ActivityRow
		{
			ActivityId = input.ActivityId,
			StartTimeLocal = input.StartTimeLocal,
			Date = DateOnly.FromDateTime(input.StartTimeLocal),
			TypeKey = typeKey,
			Name = name,
			DistanceM = distance,
			DurationS = duration,
			MovingS = Number(meta, "movingDuration"),
			CadenceLockExcludedS = fit?.CadenceLockExcludedS,
			ElevationGainM = elevationGain,
			AvgSpeedMps = Number(meta, "averageSpeed"),
			TrainingLoad = Number(meta, "activityTrainingLoad"),
			AerobicTe = Number(meta, "aerobicTrainingEffect"),
			AnaerobicTe = Number(meta, "anaerobicTrainingEffect"),
			AvgRespiration = Number(meta, "avgRespirationRate"),
			AvgHrBpm = JsonPath.Integer(JsonPath.Find(meta, "averageHR")) ?? fit?.AvgHrBpm,
			MaxHrBpm = JsonPath.Integer(JsonPath.Find(meta, "maxHR")),
			AvgPowerW = JsonPath.Integer(JsonPath.Find(meta, "avgPower")) ?? fit?.AvgPowerW,
			WPerBpm = avgPowerMeta is > 0 && avgHrMeta is > 0 ? decimal.Round(avgPowerMeta.Value / avgHrMeta.Value, 2, MidpointRounding.AwayFromZero) : fit?.WPerBpm,

			DecouplingPercent = decoupling,
			Fastest1kS = fit?.Fastest1kS ?? Split(meta, "fastestSplit_1000"),
			Fastest5kS = fit?.Fastest5kS ?? Split(meta, "fastestSplit_5000"),
			HrSource = fit?.HrSource ?? "unknown",
			ZoneProfileId = fit?.ZoneProfileId,
			Z1S = fit?.Z1S,
			Z2S = fit?.Z2S,
			Z3S = fit?.Z3S,
			Z4S = fit?.Z4S,
			Z5S = fit?.Z5S,
			WorkoutType = workoutType is { } type ? RunClassifier.WireName(type) : null,
			WorkoutRule = workoutRule,
			FitSha256 = input.FitSha256,
			FitVersion = input.FitVersion,
			ProjectorVersion = Version,
			Sets = Sets(meta),
		};
	}

	// Garmin's parent type 1 is "running" (trail_running, treadmill_running, ...).
	private static bool IsRun(JsonElement meta, string? typeKey) => typeKey == "running" || JsonPath.Integer(JsonPath.Find(meta, "activityType", "parentTypeId")) == 1;

	private static decimal? Number(JsonElement meta, string name) => JsonPath.Number(JsonPath.Find(meta, name));

	// The meta carries the fastest split to many decimals; a split taken from it is rounded like the FIT's, to one.
	private static decimal? Split(JsonElement meta, string name) => Number(meta, name) is { } value ? decimal.Round(value, 1, MidpointRounding.AwayFromZero) : null;

	private static List<StrengthSetRow> Sets(JsonElement meta)
	{
		var rows = new List<StrengthSetRow>();
		if (JsonPath.Find(meta, "summarizedExerciseSets") is not { ValueKind: JsonValueKind.Array } entries)
		{
			return rows;
		}

		var ordinal = 0;
		foreach (var entry in entries.EnumerateArray())
		{
			if (entry.ValueKind == JsonValueKind.Object)
			{
				var category = JsonPath.Text(JsonPath.Find(entry, "category"));
				var subCategory = JsonPath.Text(JsonPath.Find(entry, "subCategory"));
				rows.Add(new StrengthSetRow
				{
					Ordinal = ordinal,
					Category = category,
					SubCategory = subCategory,
					Exercise = ExerciseName(subCategory, category),
					Sets = Count(entry, "sets"),
					Reps = Count(entry, "reps"),
					MaxWeightKg = Kilograms(entry, "maxWeight"),
					VolumeKg = Kilograms(entry, "volume"),
					ProjectorVersion = Version,
				});
			}

			ordinal++;
		}

		return rows;
	}

	private static int? Count(JsonElement entry, string name) => JsonPath.Integer(JsonPath.Find(entry, name)) is >= 0 and var count ? count : null;

	// Garmin stores grams whatever the display unit; nothing is rescaled by a guessed unit. A missing, zero or negative weight is no load, not 0 kg.
	private static decimal? Kilograms(JsonElement entry, string name) => JsonPath.Number(JsonPath.Find(entry, name)) is > 0 and var grams ? grams / GramsPerKilogram : null;

	private static string ExerciseName(string? subCategory, string? category)
	{
		var key = !string.IsNullOrEmpty(subCategory) ? subCategory : !string.IsNullOrEmpty(category) ? category : UnknownExercise;
		var words = key.Split('_', StringSplitOptions.RemoveEmptyEntries).Select(Capitalize);
		return string.Join(' ', words);
	}

	private static string Capitalize(string word) => word[..1].ToUpperInvariant() + CultureInfo.InvariantCulture.TextInfo.ToLower(word[1..]);
}
