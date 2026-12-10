using System.Collections.Generic;

namespace Autonomics.Garmin.Connect;

/// <summary>The 20 daily payload keys, in the order of the <c>garmin_daily_raw.endpoint</c> check constraint (db/migrations/20261208000100_raw_landing.sql).</summary>
public static class GarminDailyEndpoints
{
	/// <summary>The key whose payload is the summary merged with the weight date range, not a path of its own.</summary>
	public const string StatsAndBody = "stats_and_body";

	public static IReadOnlyList<string> All { get; } =
	[
		"summary",
		"sleep",
		"heart_rate",
		"steps",
		"training_status",
		"stress",
		"body_battery",
		"blood_pressure",
		"hydration",
		"respiration",
		"spo2",
		"hrv",
		"training_readiness",
		"max_metrics",
		"floors",
		"weigh_ins",
		"intensity_minutes",
		StatsAndBody,
		"rhr_day",
		"fitnessage",
	];
}
