using System.Globalization;
using System.Text.Json.Nodes;

namespace Autonomics.MockGarmin;

/// <summary>Reads the committed samples (resources/samples/garmin, linked into the build output).</summary>
/// <param name="root">The samples root.</param>
/// <param name="varySamples">When on, the three daily keys vary deterministically by date (M5.25, docs/architecture/GARMIN.md section 6).</param>
public sealed class SampleStore(string root, bool varySamples)
{
	private const string DateFormat = "yyyy-MM-dd";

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

	/// <summary>The activity metas, newest <c>startTimeGMT</c> first.</summary>
	public IEnumerable<JsonNode> ReadActivityMetas() => Directory.EnumerateFiles(Path.Combine(root, "activities"), "*_meta.json")
		.Select(path => JsonNode.Parse(File.ReadAllText(path))!)
		.OrderByDescending(meta => meta["startTimeGMT"]!.GetValue<string>(), StringComparer.Ordinal);

	/// <summary>The path of the stored FIT zip, or <c>null</c> when the activity is unknown.</summary>
	public string? FindActivityZip(long id)
	{
		var path = Path.Combine(root, "activities", id.ToString(CultureInfo.InvariantCulture) + ".zip");
		return File.Exists(path) ? path : null;
	}
}
