using System.Text.Json.Serialization;

namespace Autonomics.Models;

/// <summary>The signal a weekly digest observation is about (docs/architecture/ANALYTICS.md §7).</summary>
[JsonConverter(typeof(StrictJsonStringEnumConverter))]
public enum DigestTopic
{
	/// <summary>The week's mean last-night HRV against the baseline mean.</summary>
	[JsonStringEnumMemberName("hrv")]
	Hrv,

	/// <summary>The week's mean resting heart rate against the baseline mean.</summary>
	[JsonStringEnumMemberName("restingHr")]
	RestingHr,

	/// <summary>The week's total training load against the baseline mean.</summary>
	[JsonStringEnumMemberName("load")]
	Load,

	/// <summary>The week's long-Z2 runs' distance per heartbeat against matched baseline runs.</summary>
	[JsonStringEnumMemberName("longRun")]
	LongRun,

	/// <summary>The last 4 weeks' mean weight against the 4 weeks before.</summary>
	[JsonStringEnumMemberName("weight")]
	Weight,
}
