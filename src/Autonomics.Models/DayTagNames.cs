using System;
using System.Linq;
using System.Reflection;
using System.Text.Json.Serialization;

namespace Autonomics.Models;

/// <summary>The <see cref="DayTag"/> wire names, built once for the message that lists them.</summary>
public static class DayTagNames
{
	/// <summary>The 400 message naming every <see cref="DayTag"/> by its wire name.</summary>
	public static string MustListOnlyMessage { get; } = BuildMustListOnlyMessage();

	private static string BuildMustListOnlyMessage()
	{
		var names = Enum.GetValues<DayTag>()
			.Select(tag => typeof(DayTag).GetField(tag.ToString())?.GetCustomAttribute<JsonStringEnumMemberNameAttribute>()?.Name ?? tag.ToString())
			.ToArray();

		return "Must list only " + string.Join(", ", names[..^1]) + " or " + names[^1] + ".";
	}
}
