using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace Autonomics.MockGarmin;

/// <summary>
/// The deterministic per-day variation behind <c>MockGarmin:VarySamples</c> (M5.25): the same (key, date) always produces
/// the same values, so the demo and the local stack show plausible movement instead of identical days. Pure: no clock, no
/// <see cref="Random"/> — an FNV-1a hash of the key and the date is the only source of variation.
/// </summary>
internal static class SampleVariation
{
	private const uint FnvOffsetBasis = 2166136261;
	private const uint FnvPrime = 16777619;
	private const string DateFormat = "yyyy-MM-dd";

	/// <summary>The daily keys whose sample varies by date when the flag is on.</summary>
	public static bool IsVaried(string key) => key is "hrv" or "sleep" or "training_readiness";

	/// <summary>An unsigned FNV-1a hash of <c>key|yyyy-MM-dd</c>: the same input always gives the same seed.</summary>
	public static uint Seed(string key, DateOnly day)
	{
		var hash = FnvOffsetBasis;
		foreach (var b in Encoding.UTF8.GetBytes(key + "|" + day.ToString(DateFormat, CultureInfo.InvariantCulture)))
		{
			hash ^= b;
			hash *= FnvPrime;
		}

		return hash;
	}

	/// <summary>The payload with the fields of <paramref name="day"/> shifted; the committed sample shapes are the only input.</summary>
	public static JsonNode Vary(string key, JsonNode payload, DateOnly day)
	{
		if (key == "hrv")
		{
			VaryHrv((JsonObject)payload, day);
		}
		else if (key == "sleep")
		{
			VarySleep((JsonObject)payload, day);
		}
		else if (key == "training_readiness")
		{
			VaryReadiness((JsonArray)payload, day);
		}

		return payload;
	}

	private static void VaryHrv(JsonObject payload, DateOnly day)
	{
		var summary = (JsonObject)payload["hrvSummary"]!;
		summary["lastNightAvg"] = summary["lastNightAvg"]!.GetValue<int>() + (int)(Seed("hrv", day) % 17u) - 8;
		summary["weeklyAvg"] = summary["weeklyAvg"]!.GetValue<int>() + (int)(Seed("hrv#2", day) % 9u) - 4;
	}

	private static void VarySleep(JsonObject payload, DateOnly day)
	{
		var dto = (JsonObject)payload["dailySleepDTO"]!;
		var overall = (JsonObject)((JsonObject)dto["sleepScores"]!)["overall"]!;
		overall["value"] = Math.Clamp(overall["value"]!.GetValue<int>() + (int)(Seed("sleep", day) % 21u) - 10, 0, 100);
		dto["sleepTimeSeconds"] = dto["sleepTimeSeconds"]!.GetValue<int>() + (int)(Seed("sleep#2", day) % 3600u) - 1800;
	}

	private static void VaryReadiness(JsonArray payload, DateOnly day)
	{
		for (var index = 0; index < payload.Count; index++)
		{
			var seed = Seed("training_readiness#" + index.ToString(CultureInfo.InvariantCulture), day);
			payload[index]!["score"] = seed % 8u == 0 ? 10 + (int)(seed % 16u) : 55 + (int)(seed % 21u) - 10;
		}
	}
}
