namespace Autonomics.MockGarmin;

/// <summary>Every Connect path the M2.6 client calls (docs/architecture/GARMIN.md §3), the single route table.</summary>
public static class ConnectRoutes
{
	public const string ActivityListTemplate = "/activitylist-service/activities/search/activities";

	public const string ActivityDownloadTemplate = "/download-service/files/activity/{id}";

	/// <summary>The most activities one list call may ask for (garminconnect <c>MAX_ACTIVITY_LIMIT</c>).</summary>
	public const int MaxActivityLimit = 1000;

	public static IReadOnlyList<ConnectRoute> All { get; } =
	[
		Daily("summary", "/usersummary-service/usersummary/daily/{u}?calendarDate={d}"),
		Daily("steps", "/wellness-service/wellness/dailySummaryChart/{u}?date={d}"),
		Daily("heart_rate", "/wellness-service/wellness/dailyHeartRate/{u}?date={d}"),
		Daily("sleep", "/wellness-service/wellness/dailySleepData/{u}?date={d}&nonSleepBufferMinutes=60"),
		Daily("rhr_day", "/userstats-service/wellness/daily/{u}?fromDate={d}&untilDate={d}&metricId=60"),
		Daily("body_battery", "/wellness-service/wellness/bodyBattery/reports/daily?startDate={d}&endDate={d}"),
		Daily("blood_pressure", "/bloodpressure-service/bloodpressure/range/{d}/{d}?includeAll=true"),
		Daily("max_metrics", "/metrics-service/metrics/maxmet/daily/{d}/{d}"),
		Daily("weigh_ins", "/weight-service/weight/dayview/{d}?includeAll=true"),
		Daily("stats_and_body", "/weight-service/weight/dateRange?startDate={d}&endDate={d}", "weigh_ins"),
		Daily("floors", "/wellness-service/wellness/floorsChartData/daily/{d}"),
		Daily("hydration", "/usersummary-service/usersummary/hydration/daily/{d}"),
		Daily("respiration", "/wellness-service/wellness/daily/respiration/{d}"),
		Daily("spo2", "/wellness-service/wellness/daily/spo2/{d}"),
		Daily("intensity_minutes", "/wellness-service/wellness/daily/im/{d}"),
		Daily("stress", "/wellness-service/wellness/dailyStress/{d}"),
		Daily("hrv", "/hrv-service/hrv/{d}"),
		Daily("training_readiness", "/metrics-service/metrics/trainingreadiness/{d}"),
		Daily("training_status", "/metrics-service/metrics/trainingstatus/aggregated/{d}"),
		Daily("fitnessage", "/fitnessage-service/fitnessage/{d}"),
		new("social_profile", "/userprofile-service/socialProfile", Literal: """{"displayName": "sample-user", "profileId": 90000000001}"""),
		new("gear", "/gear-service/gear/filterGear", Literal: "[]"),
		new("user_profile", "/userprofile-service/userprofile/user-settings", "metrics/user_profile.json"),
		new("devices", "/device-service/deviceregistration/devices", "metrics/devices.json"),
		new("personal_records", "/personalrecord-service/personalrecord/prs/{u}", "metrics/personal_records.json"),
	];

	private static ConnectRoute Daily(string key, string template, string? sample = null) => new(key, template, $"metrics/{sample ?? key}/2026-12-06.json");
}
