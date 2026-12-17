using System.Text.Json.Serialization;

namespace Autonomics.Models;

/// <summary>A context tag a user enters for a local day; stored in <c>day_tags</c>, user input with no raw source (docs/architecture/DATA-MODEL.md §5).</summary>
[JsonConverter(typeof(StrictJsonStringEnumConverter))]
public enum DayTag
{
	/// <summary>The user was ill.</summary>
	[JsonStringEnumMemberName("illness")]
	Illness,

	/// <summary>The user was travelling.</summary>
	[JsonStringEnumMemberName("travel")]
	Travel,

	/// <summary>The user drank alcohol.</summary>
	[JsonStringEnumMemberName("alcohol")]
	Alcohol,

	/// <summary>The user was injured.</summary>
	[JsonStringEnumMemberName("injury")]
	Injury,

	/// <summary>The user had a race.</summary>
	[JsonStringEnumMemberName("race")]
	Race,

	/// <summary>The user fasted.</summary>
	[JsonStringEnumMemberName("fast")]
	Fast,
}
