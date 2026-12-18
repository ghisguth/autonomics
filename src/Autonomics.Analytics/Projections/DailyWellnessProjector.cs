using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace Autonomics.Analytics.Projections;

/// <summary>
/// Projects one raw day into a <c>daily_wellness</c> row (ANALYTICS.md §1). Pure and versioned: the same payloads always
/// give the same row, and a change of any rule here raises <see cref="Version"/>.
/// </summary>
public static class DailyWellnessProjector
{
	/// <summary>The projector version stored in <c>daily_wellness.projector_version</c>.</summary>
	public const int Version = 4;

	private const decimal MinutesPerHour = 60m;
	private const decimal MaxNumeric41 = 1000m;

	private static readonly string[] SleepScores = ["dailySleepDTO", "sleepScores"];

	/// <summary>Gets the raw endpoints the projector reads; a day has a row when any of them has one.</summary>
	public static IReadOnlyList<string> Endpoints { get; } =
	[
		"rhr_day", "stats_and_body", "spo2", "respiration", "training_readiness", "hrv", "sleep", "stress", "body_battery", "max_metrics", "fitnessage",
		"training_status", "blood_pressure", "hydration",
	];

	/// <summary>Projects a raw day.</summary>
	/// <param name="day">The day's raw payloads.</param>
	/// <returns>The projected row.</returns>
	/// <exception cref="JsonException">A payload is not valid JSON (Postgres <c>jsonb</c> never holds such a value).</exception>
	public static DailyWellnessRow Project(DailyRawDay day)
	{
		ArgumentNullException.ThrowIfNull(day);
		var documents = new Dictionary<string, JsonDocument>(StringComparer.Ordinal);
		try
		{
			foreach (var endpoint in Endpoints)
			{
				if (day.Payloads.TryGetValue(endpoint, out var text))
				{
					documents[endpoint] = JsonDocument.Parse(text);
				}
			}

			return Build(day.Date, documents);
		}
		finally
		{
			foreach (var document in documents.Values)
			{
				document.Dispose();
			}
		}
	}

	private static DailyWellnessRow Build(DateOnly date, Dictionary<string, JsonDocument> documents)
	{
		JsonElement? Root(string endpoint) => documents.TryGetValue(endpoint, out var document) ? document.RootElement : null;

		var bloodPressure = Root("blood_pressure");
		var restingHeartRate = Root("rhr_day");
		var stats = Root("stats_and_body");
		var oxygen = Root("spo2");
		var respiration = Root("respiration");
		var readiness = NewestReadiness(Root("training_readiness"));
		var hrv = Root("hrv");
		var sleep = Root("sleep");
		var bodyBattery = Root("body_battery");
		var maxMetrics = Root("max_metrics");
		var hydration = Root("hydration");
		var device = PickDevice(Root("training_status"));

		var vo2 = JsonPath.Number(JsonPath.Find(maxMetrics, JsonPath.First, "generic", "vo2MaxPreciseValue"));
		var acclimation = JsonPath.Find(maxMetrics, JsonPath.First, "heatAltitudeAcclimation");
		var recoveryMinutes = JsonPath.Number(JsonPath.Find(readiness, "recoveryTime"));

		return new DailyWellnessRow
		{
			Date = date,
			BpSystolic = JsonPath.Integer(JsonPath.Find(bloodPressure, "measurementSummaries", JsonPath.First, "systolic")),
			BpDiastolic = JsonPath.Integer(JsonPath.Find(bloodPressure, "measurementSummaries", JsonPath.First, "diastolic")),
			RestingHrBpm = JsonPath.Integer(JsonPath.Find(restingHeartRate, "allMetrics", "metricsMap", "WELLNESS_RESTING_HEART_RATE", JsonPath.First, "value")),
			MaxHrBpm = JsonPath.Integer(JsonPath.Find(stats, "maxHeartRate")),
			Spo2AvgPercent = JsonPath.Number(JsonPath.Find(oxygen, "averageSpO2")),
			Spo2LowestPercent = JsonPath.Integer(JsonPath.Find(oxygen, "lowestSpO2")),
			Spo2SleepAvgPercent = JsonPath.Number(JsonPath.Find(oxygen, "avgSleepSpO2")),
			RespirationWakingAvg = JsonPath.Number(JsonPath.Find(respiration, "avgWakingRespirationValue")),
			RespirationSleepAvg = JsonPath.Number(JsonPath.Find(respiration, "avgSleepRespirationValue")),
			ReadinessScore = JsonPath.Integer(JsonPath.Find(readiness, "score")),
			RecoveryTimeH = OneDecimal(recoveryMinutes / MinutesPerHour),
			HrvLastNightMs = JsonPath.Integer(JsonPath.Find(hrv, "hrvSummary", "lastNightAvg")),
			Hrv7dAvgMs = JsonPath.Integer(JsonPath.Find(hrv, "hrvSummary", "weeklyAvg")),
			HrvStatus = JsonPath.Text(JsonPath.Find(hrv, "hrvSummary", "status")),
			HrvBaselineLowUpperMs = JsonPath.Integer(JsonPath.Find(hrv, "hrvSummary", "baseline", "lowUpper")),
			HrvBaselineBalancedLowMs = JsonPath.Integer(JsonPath.Find(hrv, "hrvSummary", "baseline", "balancedLow")),
			HrvBaselineBalancedUpperMs = JsonPath.Integer(JsonPath.Find(hrv, "hrvSummary", "baseline", "balancedUpper")),
			SleepScore = JsonPath.Integer(JsonPath.Find(sleep, [.. SleepScores, "overall", "value"])),
			SleepS = JsonPath.Integer(JsonPath.Find(sleep, "dailySleepDTO", "sleepTimeSeconds")),
			SleepDeepPercent = JsonPath.Integer(JsonPath.Find(sleep, [.. SleepScores, "deepPercentage", "value"])),
			SleepRemPercent = JsonPath.Integer(JsonPath.Find(sleep, [.. SleepScores, "remPercentage", "value"])),
			SleepStressAvg = JsonPath.Number(JsonPath.Find(sleep, "dailySleepDTO", "avgSleepStress")) is >= 0 and var sleepStress ? sleepStress : null,
			StressAvg = JsonPath.Integer(JsonPath.Find(Root("stress"), "avgStressLevel")) is >= 0 and var stress ? stress : null,
			BodyBatteryCharged = JsonPath.Integer(JsonPath.Find(bodyBattery, JsonPath.First, "charged")),
			BodyBatteryDrained = JsonPath.Integer(JsonPath.Find(bodyBattery, JsonPath.First, "drained")),
			Vo2Max = OneDecimal(vo2),
			FitnessAge = OneDecimal(JsonPath.Number(JsonPath.Find(Root("fitnessage"), "fitnessAge"))),
			HeatAcclimationPercent = JsonPath.Integer(JsonPath.Find(acclimation, "heatAcclimationPercentage")),
			AltitudeAcclimationPercent = JsonPath.Integer(JsonPath.Find(acclimation, "acclimationPercentage")),
			LoadAerobicLow = JsonPath.Number(device.Load("monthlyLoadAerobicLow")),
			LoadAerobicHigh = JsonPath.Number(device.Load("monthlyLoadAerobicHigh")),
			LoadAnaerobic = JsonPath.Number(device.Load("monthlyLoadAnaerobic")),
			LoadAerobicLowTargetMin = JsonPath.Number(device.Load("monthlyLoadAerobicLowTargetMin")),
			LoadAerobicLowTargetMax = JsonPath.Number(device.Load("monthlyLoadAerobicLowTargetMax")),
			LoadAerobicHighTargetMin = JsonPath.Number(device.Load("monthlyLoadAerobicHighTargetMin")),
			LoadAerobicHighTargetMax = JsonPath.Number(device.Load("monthlyLoadAerobicHighTargetMax")),
			LoadAnaerobicTargetMin = JsonPath.Number(device.Load("monthlyLoadAnaerobicTargetMin")),
			LoadAnaerobicTargetMax = JsonPath.Number(device.Load("monthlyLoadAnaerobicTargetMax")),
			LoadBalanceFeedback = JsonPath.Text(device.Load("trainingBalanceFeedbackPhrase")),
			AcuteLoad = JsonPath.Number(device.Status("acuteTrainingLoadDTO", "dailyTrainingLoadAcute")),
			ChronicLoad = JsonPath.Number(device.Status("acuteTrainingLoadDTO", "dailyTrainingLoadChronic")),
			AcuteLoadOptimalMin = JsonPath.Number(device.Status("acuteTrainingLoadDTO", "minTrainingLoadChronic")),
			AcuteLoadOptimalMax = JsonPath.Number(device.Status("acuteTrainingLoadDTO", "maxTrainingLoadChronic")),
			AcwrStatus = JsonPath.Text(device.Status("acuteTrainingLoadDTO", "acwrStatus")),
			Acwr = JsonPath.Number(device.Status("acuteTrainingLoadDTO", "dailyAcuteChronicWorkloadRatio")),
			TrainingStatus = JsonPath.Integer(device.Status("trainingStatus")),
			FitnessTrend = JsonPath.Integer(device.Status("fitnessTrend")),
			TrainingDeviceId = device.Id,
			Steps = JsonPath.Integer(JsonPath.Find(stats, "totalSteps")),
			StepGoal = JsonPath.Integer(JsonPath.Find(stats, "dailyStepGoal")),
			VigorousMinutes = JsonPath.Integer(JsonPath.Find(stats, "vigorousIntensityMinutes")),
			ActiveKcal = JsonPath.Number(JsonPath.Find(stats, "activeKilocalories")),
			BmrKcal = JsonPath.Number(JsonPath.Find(stats, "bmrKilocalories")),
			HydrationMl = JsonPath.Number(JsonPath.Find(hydration, "valueInML")),
			SweatLossMl = JsonPath.Number(JsonPath.Find(hydration, "sweatLossInML")),
			SourceEndpoints = [.. documents.Keys.Order(StringComparer.Ordinal)],
			ProjectorVersion = Version,
		};
	}

	/// <summary>Rounds to one decimal for a <c>numeric(4,1)</c> column; a value that column cannot hold (1000 or more) is null, not an overflow.</summary>
	private static decimal? OneDecimal(decimal? value)
	{
		if (value is not { } number)
		{
			return null;
		}

		var rounded = Math.Round(number, 1, MidpointRounding.AwayFromZero);
		return Math.Abs(rounded) < MaxNumeric41 ? rounded : null;
	}

	/// <summary>The newest entry by <c>timestamp</c> (an ISO text, so ordinal order is time order); Garmin's list order is not relied on.</summary>
	private static JsonElement? NewestReadiness(JsonElement? root)
	{
		if (root is not { } element)
		{
			return null;
		}

		if (element.ValueKind == JsonValueKind.Object)
		{
			return element;
		}

		if (element.ValueKind != JsonValueKind.Array)
		{
			return null;
		}

		JsonElement? best = null;
		string? bestStamp = null;
		foreach (var entry in element.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Object))
		{
			var stamp = JsonPath.Text(JsonPath.Find(entry, "timestamp"));
			if (best is null || string.CompareOrdinal(stamp, bestStamp) > 0)
			{
				best = entry;
				bestStamp = stamp;
			}
		}

		return best;
	}

	/// <summary>
	/// One device per day for both training-status maps: the entry flagged <c>primaryTrainingDevice</c>, else the latest
	/// <c>calendarDate</c>, else the smallest id. JSON object key order is never consulted.
	/// </summary>
	private static TrainingDevice PickDevice(JsonElement? root)
	{
		var loads = JsonPath.Find(root, "mostRecentTrainingLoadBalance", "metricsTrainingLoadBalanceDTOMap");
		var statuses = JsonPath.Find(root, "mostRecentTrainingStatus", "latestTrainingStatusData");
		var candidates = new Dictionary<string, Candidate>(StringComparer.Ordinal);
		foreach (var map in new[] { loads, statuses })
		{
			if (map is not { ValueKind: JsonValueKind.Object } objectMap)
			{
				continue;
			}

			foreach (var property in objectMap.EnumerateObject())
			{
				if (!long.TryParse(property.Name, NumberStyles.None, CultureInfo.InvariantCulture, out var id))
				{
					continue;
				}

				var flagged = JsonPath.Find(property.Value, "primaryTrainingDevice") is { ValueKind: JsonValueKind.True };
				var calendarDate = JsonPath.Text(JsonPath.Find(property.Value, "calendarDate"));
				candidates[property.Name] = candidates.TryGetValue(property.Name, out var known)
					? new Candidate(id, known.Flagged || flagged, Later(known.CalendarDate, calendarDate))
					: new Candidate(id, flagged, calendarDate);
			}
		}

		if (candidates.Count == 0)
		{
			return new TrainingDevice(null, null, null, loads, statuses);
		}

		var (key, chosen) = candidates
			.OrderByDescending(c => c.Value.Flagged)
			.ThenByDescending(c => c.Value.CalendarDate, StringComparer.Ordinal)
			.ThenBy(c => c.Value.Id)
			.First();
		return new TrainingDevice(chosen.Id, key, key, loads, statuses);
	}

	private static string? Later(string? left, string? right) => string.CompareOrdinal(left, right) >= 0 ? left : right;

	private sealed record Candidate(long Id, bool Flagged, string? CalendarDate);

	private sealed record TrainingDevice(long? Id, string? LoadKey, string? StatusKey, JsonElement? LoadMap, JsonElement? StatusMap)
	{
		public JsonElement? Load(string name) => LoadKey is null ? null : JsonPath.Find(LoadMap, LoadKey, name);

		public JsonElement? Status(params string[] path) => StatusKey is null ? null : JsonPath.Find(StatusMap, [StatusKey, .. path]);
	}
}
