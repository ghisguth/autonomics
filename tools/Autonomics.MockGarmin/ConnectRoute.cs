using System.Globalization;

namespace Autonomics.MockGarmin;

/// <summary>
/// One Connect GET route. <paramref name="Template"/> is the request as garminconnect 0.3.3 sends it: <c>{u}</c> is the
/// display name segment (accepted, not checked), each <c>{d}</c> a <c>yyyy-MM-dd</c> date in the path or query string.
/// The body is the sample file under the samples root, or the literal JSON when there is no sample.
/// </summary>
/// <param name="Key">The sample key (the directory under <c>metrics/</c> for daily routes).</param>
/// <param name="Template">Path and query, e.g. <c>/hrv-service/hrv/{d}</c>.</param>
/// <param name="File">Sample file relative to the samples root, or <c>null</c> for <paramref name="Literal"/>.</param>
/// <param name="Literal">JSON served when there is no sample file.</param>
public sealed record ConnectRoute(string Key, string Template, string? File = null, string? Literal = null)
{
	private const string DatePlaceholder = "{d}";

	/// <summary>The route pattern: the template's path with every date segment numbered (<c>{d0}</c>, <c>{d1}</c>).</summary>
	public string Pattern
	{
		get
		{
			var parts = Template.Split('?', 2)[0].Split(DatePlaceholder);
			return string.Concat(parts.Select((part, index) => index == 0 ? part : "{d" + (index - 1).ToString(CultureInfo.InvariantCulture) + "}" + part));
		}
	}

	/// <summary>The query parameters that carry a date, in template order.</summary>
	public IReadOnlyList<string> DateQueryNames => [.. Template.Split('?', 2).ElementAtOrDefault(1)?.Split('&').Select(pair => pair.Split('=', 2)).Where(pair => pair.Length == 2 && pair[1] == DatePlaceholder).Select(pair => pair[0]) ?? []];

	/// <summary>The number of dates in the path.</summary>
	public int DatePathCount => Template.Split('?', 2)[0].Split(DatePlaceholder).Length - 1;

	/// <summary>The request URL for a display name and a date.</summary>
	public Uri Url(string displayName, string date) => new(Template.Replace("{u}", displayName, StringComparison.Ordinal).Replace(DatePlaceholder, date, StringComparison.Ordinal), UriKind.Relative);
}
