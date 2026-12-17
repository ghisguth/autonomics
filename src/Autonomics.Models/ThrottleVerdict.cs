using System.Text.Json.Serialization;

namespace Autonomics.Models;

/// <summary>What one Readiness Throttle signal says for a day (docs/architecture/ANALYTICS.md §8).</summary>
[JsonConverter(typeof(StrictJsonStringEnumConverter))]
public enum ThrottleVerdict
{
	/// <summary>The signal's rule fired.</summary>
	[JsonStringEnumMemberName("fired")]
	Fired,

	/// <summary>The signal was evaluated and its rule did not fire.</summary>
	[JsonStringEnumMemberName("clear")]
	Clear,

	/// <summary>The signal could not be evaluated: no value, or too short a baseline.</summary>
	[JsonStringEnumMemberName("noData")]
	NoData,
}
