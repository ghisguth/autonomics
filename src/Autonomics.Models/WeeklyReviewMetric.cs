using System.Text.Json.Serialization;

namespace Autonomics.Models;

/// <summary>The metric a weekly review row is about (docs/architecture/ANALYTICS.md §7).</summary>
[JsonConverter(typeof(StrictJsonStringEnumConverter))]
public enum WeeklyReviewMetric
{
	/// <summary>The week's training load over all activities.</summary>
	[JsonStringEnumMemberName("totalLoad")]
	TotalLoad,

	/// <summary>The week's run distance in kilometres.</summary>
	[JsonStringEnumMemberName("runDistanceKm")]
	RunDistanceKm,

	/// <summary>The week's strength sessions.</summary>
	[JsonStringEnumMemberName("strengthSessions")]
	StrengthSessions,

	/// <summary>The week's mean last-night HRV in ms.</summary>
	[JsonStringEnumMemberName("hrvLastNightMs")]
	HrvLastNightMs,

	/// <summary>The week's nightly sleep in seconds, over the nights that have sleep.</summary>
	[JsonStringEnumMemberName("sleepS")]
	SleepS,

	/// <summary>The week's last body weight in kg.</summary>
	[JsonStringEnumMemberName("weightKg")]
	WeightKg,
}
