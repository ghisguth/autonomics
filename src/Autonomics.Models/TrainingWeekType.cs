using System.Text.Json.Serialization;

namespace Autonomics.Models;

/// <summary>One week's role in a training block's wave (docs/architecture/ANALYTICS.md §8); a <c>deload</c> week softens the Throttle's strength guidance.</summary>
[JsonConverter(typeof(StrictJsonStringEnumConverter))]
public enum TrainingWeekType
{
	/// <summary>A heavy accumulation week.</summary>
	[JsonStringEnumMemberName("build")]
	Build,

	/// <summary>A recovery week: the Throttle's strength guidance drops to 2 sets at 3–4 RIR.</summary>
	[JsonStringEnumMemberName("deload")]
	Deload,

	/// <summary>A race-specific week.</summary>
	[JsonStringEnumMemberName("push")]
	Push,

	/// <summary>A re-test week.</summary>
	[JsonStringEnumMemberName("test")]
	Test,
}
