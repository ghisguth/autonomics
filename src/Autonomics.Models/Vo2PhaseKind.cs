using System.Text.Json.Serialization;

namespace Autonomics.Models;

/// <summary>The direction of a VO2 max trend phase (docs/architecture/ANALYTICS.md §9).</summary>
[JsonConverter(typeof(StrictJsonStringEnumConverter))]
public enum Vo2PhaseKind
{
	/// <summary>The 28-day mean rose by at least 0.5 over a run of rising days.</summary>
	[JsonStringEnumMemberName("improvement")]
	Improvement,

	/// <summary>The 28-day mean fell by at least 0.5 over a run of falling days.</summary>
	[JsonStringEnumMemberName("decline")]
	Decline,

	/// <summary>Anything else: flat, or a rise or fall too small to count.</summary>
	[JsonStringEnumMemberName("plateau")]
	Plateau,
}
