using System.Text.Json.Nodes;

namespace Autonomics.MockGarmin;

/// <summary>Reads the committed samples (resources/samples/garmin, linked into the build output).</summary>
public sealed class SampleStore(string root)
{
	/// <summary>The sample as stored, or with a top-level <c>calendarDate</c> rewritten to <paramref name="calendarDate"/>.</summary>
	public string ReadJson(string file, string? calendarDate)
	{
		var text = File.ReadAllText(Path.Combine(root, file));
		if (calendarDate is null || JsonNode.Parse(text) is not JsonObject { } payload || !payload.ContainsKey("calendarDate"))
		{
			return text;
		}

		payload["calendarDate"] = calendarDate;
		return payload.ToJsonString();
	}

	/// <summary>The activity metas, newest <c>startTimeGMT</c> first.</summary>
	public IEnumerable<JsonNode> ReadActivityMetas() => Directory.EnumerateFiles(Path.Combine(root, "activities"), "*_meta.json")
		.Select(path => JsonNode.Parse(File.ReadAllText(path))!)
		.OrderByDescending(meta => meta["startTimeGMT"]!.GetValue<string>(), StringComparer.Ordinal);

	/// <summary>The path of the stored FIT zip, or <c>null</c> when the activity is unknown.</summary>
	public string? FindActivityZip(long id)
	{
		var path = Path.Combine(root, "activities", id.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".zip");
		return File.Exists(path) ? path : null;
	}
}
