using System.Text.Json.Serialization;

namespace Autonomics.Models;

/// <summary>The coarse kind of an activity as the rollups count it and the activities list names it.</summary>
[JsonConverter(typeof(StrictJsonStringEnumConverter))]
public enum ActivityKind
{
	/// <summary>Anything that is not one of the others (walks, hikes, cycling, no type at all).</summary>
	[JsonStringEnumMemberName("other")]
	Other,

	/// <summary>A run: the run classification gave it a workout type.</summary>
	[JsonStringEnumMemberName("run")]
	Run,

	/// <summary>A strength session.</summary>
	[JsonStringEnumMemberName("strength")]
	Strength,

	/// <summary>A swim.</summary>
	[JsonStringEnumMemberName("swim")]
	Swim,
}
