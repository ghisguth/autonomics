using System;
using System.Collections.Generic;
using System.Linq;

using Autonomics.Models;

namespace Autonomics.Storage;

/// <summary>
/// The text stored in <c>sync_runs.trigger</c>, <c>sync_runs.status</c>, <c>hr_zone_profiles.method</c>, <c>body_measurements.kind</c>, <c>day_tags.tag</c> and <c>activity_workout_overrides.workout_type</c>
/// for each enum value. The database keeps snake_case text (DATA-MODEL.md §5), so the mapping is explicit rather than derived from enum names.
/// </summary>
public static class WireValues
{
	private static readonly Dictionary<SyncTrigger, string> Triggers = new()
	{
		[SyncTrigger.Schedule] = "schedule",
		[SyncTrigger.Manual] = "manual",
		[SyncTrigger.CatchUp] = "catch_up",
		[SyncTrigger.Backfill] = "backfill",
	};

	private static readonly Dictionary<SyncRunStatus, string> Statuses = new()
	{
		[SyncRunStatus.Running] = "running",
		[SyncRunStatus.Succeeded] = "succeeded",
		[SyncRunStatus.Partial] = "partial",
		[SyncRunStatus.Failed] = "failed",
		[SyncRunStatus.Skipped] = "skipped",
		[SyncRunStatus.Stub] = "stub",
	};

	private static readonly Dictionary<HrZoneMethod, string> Methods = new()
	{
		[HrZoneMethod.PercentMax] = "percent_max",
		[HrZoneMethod.Hrr] = "hrr",
		[HrZoneMethod.Garmin] = "garmin",
	};

	private static readonly Dictionary<FitIndexKind, string> FitIndexKinds = new()
	{
		[FitIndexKind.Scale] = "scale",
		[FitIndexKind.Tape] = "tape",
	};

	private static readonly Dictionary<DayTag, string> DayTags = new()
	{
		[DayTag.Illness] = "illness",
		[DayTag.Travel] = "travel",
		[DayTag.Alcohol] = "alcohol",
		[DayTag.Injury] = "injury",
		[DayTag.Race] = "race",
		[DayTag.Fast] = "fast",
	};

	private static readonly Dictionary<WorkoutType, string> WorkoutTypes = new()
	{
		[WorkoutType.Threshold] = "threshold",
		[WorkoutType.Intervals] = "intervals",
		[WorkoutType.Vo2Max] = "vo2max",
		[WorkoutType.Sprint] = "sprint",
		[WorkoutType.LongZ2] = "longZ2",
		[WorkoutType.BaseRecovery] = "baseRecovery",
		[WorkoutType.Trail] = "trail",
		[WorkoutType.Treadmill] = "treadmill",
		[WorkoutType.Other] = "other",
	};

	/// <summary>Returns the stored text of a trigger.</summary>
	/// <param name="trigger">The trigger.</param>
	/// <returns>The column value.</returns>
	public static string ToText(SyncTrigger trigger) => Triggers[trigger];

	/// <summary>Returns the stored text of a status.</summary>
	/// <param name="status">The status.</param>
	/// <returns>The column value.</returns>
	public static string ToText(SyncRunStatus status) => Statuses[status];

	/// <summary>Returns the stored text of an HR zone method.</summary>
	/// <param name="method">The method.</param>
	/// <returns>The column value.</returns>
	public static string ToText(HrZoneMethod method) => Methods[method];

	/// <summary>Returns the stored text of a FitIndex file kind.</summary>
	/// <param name="kind">The kind.</param>
	/// <returns>The column value.</returns>
	public static string ToText(FitIndexKind kind) => FitIndexKinds[kind];

	/// <summary>Returns the stored text of a day tag.</summary>
	/// <param name="tag">The tag.</param>
	/// <returns>The column value.</returns>
	public static string ToText(DayTag tag) => DayTags[tag];

	/// <summary>Returns the stored text of a workout type.</summary>
	/// <param name="workoutType">The type.</param>
	/// <returns>The column value.</returns>
	public static string ToText(WorkoutType workoutType) => WorkoutTypes[workoutType];

	/// <summary>Parses a stored trigger.</summary>
	/// <param name="text">The column value.</param>
	/// <returns>The trigger.</returns>
	public static SyncTrigger ParseTrigger(string text) => Parse(Triggers, text, "sync_runs.trigger");

	/// <summary>Parses a stored status.</summary>
	/// <param name="text">The column value.</param>
	/// <returns>The status.</returns>
	public static SyncRunStatus ParseStatus(string text) => Parse(Statuses, text, "sync_runs.status");

	/// <summary>Parses a stored HR zone method.</summary>
	/// <param name="text">The column value.</param>
	/// <returns>The method.</returns>
	public static HrZoneMethod ParseHrZoneMethod(string text) => Parse(Methods, text, "hr_zone_profiles.method");

	/// <summary>Parses a stored FitIndex file kind.</summary>
	/// <param name="text">The column value.</param>
	/// <returns>The kind.</returns>
	public static FitIndexKind ParseFitIndexKind(string text) => Parse(FitIndexKinds, text, "fitindex_uploads.kind");

	/// <summary>Parses a stored day tag.</summary>
	/// <param name="text">The column value.</param>
	/// <returns>The tag.</returns>
	public static DayTag ParseDayTag(string text) => Parse(DayTags, text, "day_tags.tag");

	/// <summary>Parses a stored workout type.</summary>
	/// <param name="text">The column value.</param>
	/// <returns>The type.</returns>
	public static WorkoutType ParseWorkoutType(string text) => Parse(WorkoutTypes, text, "activity_workout_overrides.workout_type");

	private static TEnum Parse<TEnum>(Dictionary<TEnum, string> map, string text, string column)
		where TEnum : struct, Enum
	{
		foreach (var pair in map.Where(pair => string.Equals(pair.Value, text, StringComparison.Ordinal)))
		{
			return pair.Key;
		}

		throw new InvalidOperationException($"Unknown {column} value '{text}'.");
	}
}
