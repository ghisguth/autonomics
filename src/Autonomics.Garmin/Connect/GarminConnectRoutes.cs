using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Autonomics.Garmin.Connect;

/// <summary>The Connect paths exactly as garminconnect 0.3.3 sends them (docs/architecture/GARMIN.md §3). <c>{u}</c> is the escaped display name, <c>{d}</c> the day as <c>yyyy-MM-dd</c>, <c>{pk}</c> the profile id.</summary>
internal static class GarminConnectRoutes
{
	public const string SocialProfile = "/userprofile-service/socialProfile";

	public const string ActivityList = "/activitylist-service/activities/search/activities";

	public const string DateRange = "/weight-service/weight/dateRange?startDate={d}&endDate={d}";

	private static readonly Dictionary<string, string> Daily = new(StringComparer.Ordinal)
	{
		["summary"] = "/usersummary-service/usersummary/daily/{u}?calendarDate={d}",
		["steps"] = "/wellness-service/wellness/dailySummaryChart/{u}?date={d}",
		["heart_rate"] = "/wellness-service/wellness/dailyHeartRate/{u}?date={d}",
		["sleep"] = "/wellness-service/wellness/dailySleepData/{u}?date={d}&nonSleepBufferMinutes=60",
		["rhr_day"] = "/userstats-service/wellness/daily/{u}?fromDate={d}&untilDate={d}&metricId=60",
		["body_battery"] = "/wellness-service/wellness/bodyBattery/reports/daily?startDate={d}&endDate={d}",
		["blood_pressure"] = "/bloodpressure-service/bloodpressure/range/{d}/{d}?includeAll=True",
		["weigh_ins"] = "/weight-service/weight/dayview/{d}?includeAll=True",
		["max_metrics"] = "/metrics-service/metrics/maxmet/daily/{d}/{d}",
		["floors"] = "/wellness-service/wellness/floorsChartData/daily/{d}",
		["hydration"] = "/usersummary-service/usersummary/hydration/daily/{d}",
		["respiration"] = "/wellness-service/wellness/daily/respiration/{d}",
		["spo2"] = "/wellness-service/wellness/daily/spo2/{d}",
		["intensity_minutes"] = "/wellness-service/wellness/daily/im/{d}",
		["stress"] = "/wellness-service/wellness/dailyStress/{d}",
		["hrv"] = "/hrv-service/hrv/{d}",
		["training_readiness"] = "/metrics-service/metrics/trainingreadiness/{d}",
		["training_status"] = "/metrics-service/metrics/trainingstatus/aggregated/{d}",
		["fitnessage"] = "/fitnessage-service/fitnessage/{d}",
	};

	private static readonly Dictionary<string, string> Profiles = new(StringComparer.Ordinal)
	{
		["user_profile"] = "/userprofile-service/userprofile/user-settings",
		["devices"] = "/device-service/deviceregistration/devices",
		["personal_records"] = "/personalrecord-service/personalrecord/prs/{u}",
		[GarminProfileKinds.Gear] = "/gear-service/gear/filterGear?userProfilePk={pk}",
	};

	/// <summary>Gets the path and query of a daily key. <c>stats_and_body</c> has no path of its own: its two requests are <c>summary</c> and <see cref="DateRange"/>.</summary>
	public static string DailyTemplate(string endpoint) => Daily.TryGetValue(endpoint, out var template)
		? template
		: throw new ArgumentOutOfRangeException(nameof(endpoint), endpoint, "Not a daily endpoint.");

	public static string ProfileTemplate(string kind) => Profiles.TryGetValue(kind, out var template)
		? template
		: throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not a profile kind.");

	/// <summary>Gets every daily and profile template that carries the display name as <c>{u}</c>.</summary>
	public static IEnumerable<string> DisplayNameTemplates() => Daily.Values.Concat(Profiles.Values).Where(template => template.Contains("{u}", StringComparison.Ordinal));

	public static string Fill(string template, string? displayName, DateOnly? day, long? profileId)
	{
		var text = template;
		if (displayName is not null)
		{
			text = text.Replace("{u}", Uri.EscapeDataString(displayName), StringComparison.Ordinal);
		}

		if (day is { } date)
		{
			text = text.Replace("{d}", date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), StringComparison.Ordinal);
		}

		return profileId is { } pk ? text.Replace("{pk}", pk.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal) : text;
	}
}
