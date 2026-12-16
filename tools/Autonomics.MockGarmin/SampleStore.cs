using System.Globalization;
using System.Text.Json.Nodes;

namespace Autonomics.MockGarmin;

/// <summary>Reads the committed samples (resources/samples/garmin, linked into the build output).</summary>
/// <param name="root">The samples root.</param>
/// <param name="time">The clock anchoring the synthetic activities' dates; read only when <paramref name="varySamples"/> is on.</param>
/// <param name="varySamples">When on, the three daily keys vary deterministically by date and synthetic activities join the list (M5.25, docs/architecture/GARMIN.md section 6).</param>
public sealed class SampleStore(string root, TimeProvider time, bool varySamples)
{
	/// <summary>The wire format of every date the mock parses or renders; shared with <see cref="SampleVariation"/> and <see cref="MockEndpoints"/>.</summary>
	internal const string DateFormat = "yyyy-MM-dd";

	private const string StartTimeFormat = "yyyy-MM-dd HH:mm:ss";

	private const long RunningTemplateId = 90000000010;
	private const long StrengthTemplateId = 90000000011;

	/// <summary>The first synthetic activity id; <see cref="SyntheticCount"/> weekly activities follow it, spanning the 60-day sync window.</summary>
	private const long SyntheticIdBase = 90000000100;

	private const int SyntheticCount = 8;

	/// <summary>The earliest local hour a synthetic activity may start.</summary>
	private const int StartHourBase = 7;

	/// <summary>The fixed offset from UTC to the samples' local time zone.</summary>
	private const int LocalOffsetHours = -8;

	/// <summary>The synthetic runs' pace: the moving seconds of a run are its distance divided by it.</summary>
	private const double RunMetersPerSecond = 3.0;

	/// <summary>Kept on purpose: the activity list is read per request, and the cache limits each template to one disk read.</summary>
	private readonly JsonNode?[] _activityTemplates = new JsonNode?[2];

	/// <summary>
	/// The sample as stored, or with a top-level <c>calendarDate</c> rewritten to <paramref name="calendarDate"/>; with the flag on,
	/// the three daily keys instead vary their values deterministically by <paramref name="calendarDate"/>.
	/// </summary>
	public string ReadJson(string file, string? calendarDate)
	{
		var text = File.ReadAllText(Path.Combine(root, file));
		if (calendarDate is null || JsonNode.Parse(text) is not JsonNode { } payload)
		{
			return text;
		}

		var key = Path.GetFileName(Path.GetDirectoryName(file));
		if (varySamples && key is not null && SampleVariation.IsVaried(key) && DateOnly.TryParseExact(calendarDate, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
		{
			return SampleVariation.Vary(key, payload, day).ToJsonString();
		}

		if (payload is not JsonObject { } rewrite || !rewrite.ContainsKey("calendarDate"))
		{
			return text;
		}

		rewrite["calendarDate"] = calendarDate;
		return rewrite.ToJsonString();
	}

	/// <summary>The activity metas, newest <c>startTimeGMT</c> first; with the flag on, synthetic activities across the last 60 days join them.</summary>
	public IEnumerable<JsonNode> ReadActivityMetas()
	{
		var metas = Directory.EnumerateFiles(Path.Combine(root, "activities"), "*_meta.json")
			.Select(path => JsonNode.Parse(File.ReadAllText(path))!);
		if (varySamples)
		{
			metas = metas.Concat(SyntheticMetas());
		}

		return metas.OrderByDescending(meta => meta["startTimeGMT"]!.GetValue<string>(), StringComparer.Ordinal);
	}

	/// <summary>The path of the stored FIT zip, or <c>null</c> when the activity is unknown; a synthetic id serves its template's zip.</summary>
	public string? FindActivityZip(long id)
	{
		var path = ActivityZip(id.ToString(CultureInfo.InvariantCulture));
		if (File.Exists(path))
		{
			return path;
		}

		if (varySamples && id is > SyntheticIdBase and <= SyntheticIdBase + SyntheticCount)
		{
			var templateId = TemplateId(IsRun(id - SyntheticIdBase));
			var templatePath = ActivityZip(templateId.ToString(CultureInfo.InvariantCulture));
			return File.Exists(templatePath) ? templatePath : null;
		}

		return null;
	}

	/// <summary>The one parity rule: an odd offset from <see cref="SyntheticIdBase"/> is a run, an even offset a strength session.</summary>
	private static bool IsRun(long offsetFromIdBase) => offsetFromIdBase % 2 == 1;

	private static long TemplateId(bool isRun) => isRun ? RunningTemplateId : StrengthTemplateId;

	private IEnumerable<JsonNode> SyntheticMetas()
	{
		var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
		for (var k = 1; k <= SyntheticCount; k++)
		{
			var day = today.AddDays(-7 * k);
			var id = SyntheticIdBase + k;
			var isRun = IsRun(k);
			var meta = ActivityTemplate(isRun).DeepClone();
			var seed = SampleVariation.Seed("activity" + id.ToString(CultureInfo.InvariantCulture), day);
			var minuteOfDay = (int)(seed % 600u);
			var start = new DateTime(day.Year, day.Month, day.Day, StartHourBase + (minuteOfDay / 60), minuteOfDay % 60, (int)((seed >> 16) % 60u), DateTimeKind.Utc);
			meta["activityId"] = id;
			meta["activityName"] = (isRun ? "Sample run " : "Sample strength ") + day.ToString(DateFormat, CultureInfo.InvariantCulture);
			meta["startTimeGMT"] = start.ToString(StartTimeFormat, CultureInfo.InvariantCulture);
			meta["startTimeLocal"] = start.AddHours(LocalOffsetHours).ToString(StartTimeFormat, CultureInfo.InvariantCulture);
			if (isRun)
			{
				var distance = 8000 + (int)(seed / 600u % 6000u);
				meta["distance"] = distance;
				meta["duration"] = (int)(distance / RunMetersPerSecond) + (int)((seed >> 8) % 120u);
			}
			else
			{
				meta["distance"] = 0;
				meta["duration"] = 1800 + (int)((seed >> 8) % 1800u);
			}

			yield return meta;
		}
	}

	private JsonNode ActivityTemplate(bool isRun)
	{
		var slot = isRun ? 0 : 1;
		if (_activityTemplates[slot] is JsonNode { } cached)
		{
			return cached;
		}

		var template = JsonNode.Parse(File.ReadAllText(Path.Combine(root, "activities", TemplateId(isRun).ToString(CultureInfo.InvariantCulture) + "_meta.json")))!;
		_activityTemplates[slot] = template;
		return template;
	}

	private string ActivityZip(string id) => Path.Combine(root, "activities", id + ".zip");
}
