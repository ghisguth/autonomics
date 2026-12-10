using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace Autonomics.Garmin.Connect;

/// <summary>Keeps the display name, which six Connect paths carry as a path segment, out of exported traces.</summary>
public static class GarminTelemetry
{
	private const string Placeholder = "{u}";

	private static readonly string[] Prefixes =
	[
		.. GarminConnectRoutes.DisplayNameTemplates()
			.Select(template => template[..template.IndexOf(Placeholder, StringComparison.Ordinal)])
			.Distinct(StringComparer.Ordinal),
	];

	/// <summary>
	/// Replaces the display name in the name and the string tags of an HTTP client activity with <c>{u}</c>. An activity whose
	/// <c>url.full</c> (or <c>url.path</c>) is not a Connect path with a display name is left untouched.
	/// </summary>
	/// <param name="activity">The finished activity.</param>
	public static void Redact(Activity activity)
	{
		ArgumentNullException.ThrowIfNull(activity);
		var path = PathOf(activity);
		if (path is null)
		{
			return;
		}

		var replacements = new List<(string From, string To)>();
		foreach (var prefix in Prefixes)
		{
			if (!path.StartsWith(prefix, StringComparison.Ordinal))
			{
				continue;
			}

			var rest = path[prefix.Length..];
			var end = rest.AsSpan().IndexOfAny('/', '?');
			var segment = end < 0 ? rest : rest[..end];
			if (segment.Length == 0)
			{
				continue;
			}

			var to = prefix + Placeholder;
			replacements.Add((prefix + segment, to));
			replacements.Add((prefix + Uri.UnescapeDataString(segment), to));
		}

		if (replacements.Count == 0)
		{
			return;
		}

		foreach (var (from, to) in replacements)
		{
			foreach (var tag in activity.TagObjects.ToList())
			{
				if (tag.Value is string text && text.Contains(from, StringComparison.Ordinal))
				{
					activity.SetTag(tag.Key, text.Replace(from, to, StringComparison.Ordinal));
				}
			}

			if (activity.DisplayName.Contains(from, StringComparison.Ordinal))
			{
				activity.DisplayName = activity.DisplayName.Replace(from, to, StringComparison.Ordinal);
			}
		}
	}

	private static string? PathOf(Activity activity)
	{
		if (activity.GetTagItem("url.full") is string full)
		{
			return Uri.TryCreate(full, UriKind.Absolute, out var uri) ? uri.AbsolutePath : null;
		}

		return activity.GetTagItem("url.path") as string;
	}
}
