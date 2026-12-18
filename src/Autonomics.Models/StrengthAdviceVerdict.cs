using System.Text.Json.Serialization;

namespace Autonomics.Models;

/// <summary>What the double-progression advisor says of one configured exercise after its latest session (docs/architecture/ANALYTICS.md §6).</summary>
[JsonConverter(typeof(StrictJsonStringEnumConverter))]
public enum StrengthAdviceVerdict
{
	/// <summary>Every working set reached the top of the rep range: add load.</summary>
	[JsonStringEnumMemberName("addLoad")]
	AddLoad,

	/// <summary>The reps landed mid-range: keep the weight.</summary>
	[JsonStringEnumMemberName("hold")]
	Hold,

	/// <summary>Every working set reached two reps over the top of the range: the weight is too light.</summary>
	[JsonStringEnumMemberName("tooLight")]
	TooLight,
}
