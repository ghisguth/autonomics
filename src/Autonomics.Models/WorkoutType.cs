using System.Text.Json.Serialization;

namespace Autonomics.Models;

/// <summary>The kind of run a classification rule assigns (docs/architecture/ANALYTICS.md §4).</summary>
[JsonConverter(typeof(StrictJsonStringEnumConverter))]
public enum WorkoutType
{
	/// <summary>A threshold session.</summary>
	[JsonStringEnumMemberName("threshold")]
	Threshold,

	/// <summary>Interval repeats.</summary>
	[JsonStringEnumMemberName("intervals")]
	Intervals,

	/// <summary>A VO2max session.</summary>
	[JsonStringEnumMemberName("vo2max")]
	Vo2Max,

	/// <summary>A sprint session.</summary>
	[JsonStringEnumMemberName("sprint")]
	Sprint,

	/// <summary>A long run in zone 2.</summary>
	[JsonStringEnumMemberName("longZ2")]
	LongZ2,

	/// <summary>A base or recovery run.</summary>
	[JsonStringEnumMemberName("baseRecovery")]
	BaseRecovery,

	/// <summary>A trail run.</summary>
	[JsonStringEnumMemberName("trail")]
	Trail,

	/// <summary>A treadmill run: kept out of the outdoor like-for-like comparisons, foot-pod pace never enters a verdict.</summary>
	[JsonStringEnumMemberName("treadmill")]
	Treadmill,

	/// <summary>Anything else.</summary>
	[JsonStringEnumMemberName("other")]
	Other,
}
