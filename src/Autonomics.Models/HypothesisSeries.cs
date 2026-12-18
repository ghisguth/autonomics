using System.Text.Json.Serialization;

namespace Autonomics.Models;

/// <summary>The weekly series a hypothesis predicts from or onto; a <c>Change</c> member is the first difference.</summary>
[JsonConverter(typeof(StrictJsonStringEnumConverter))]
public enum HypothesisSeries
{
	/// <summary>The week-over-week change of the VO2 max.</summary>
	[JsonStringEnumMemberName("vo2MaxChange")]
	Vo2MaxChange,

	/// <summary>The week-over-week change of the lean ratio (1 − body fat / 100).</summary>
	[JsonStringEnumMemberName("leanRatioChange")]
	LeanRatioChange,

	/// <summary>The sleep score.</summary>
	[JsonStringEnumMemberName("sleepScore")]
	SleepScore,

	/// <summary>The sleep duration in hours: the weekly mean of the daily seconds divided by 3600.</summary>
	[JsonStringEnumMemberName("sleepDurationHours")]
	SleepDurationHours,

	/// <summary>The last-night HRV in ms.</summary>
	[JsonStringEnumMemberName("hrvLastNight")]
	HrvLastNight,

	/// <summary>The high aerobic load.</summary>
	[JsonStringEnumMemberName("loadAerobicHigh")]
	LoadAerobicHigh,

	/// <summary>The trailing 3-week mean of the high aerobic load, null until all 3 weeks have one.</summary>
	[JsonStringEnumMemberName("loadAerobicHigh3WeekMean")]
	LoadAerobicHigh3WeekMean,

	/// <summary>The anaerobic load.</summary>
	[JsonStringEnumMemberName("loadAnaerobic")]
	LoadAnaerobic,

	/// <summary>The acute:chronic workload ratio.</summary>
	[JsonStringEnumMemberName("acwr")]
	Acwr,

	/// <summary>The week-over-week change of the resting heart rate.</summary>
	[JsonStringEnumMemberName("restingHrChange")]
	RestingHrChange,

	/// <summary>The week-over-week change of the last-night HRV.</summary>
	[JsonStringEnumMemberName("hrvChange")]
	HrvChange,

	/// <summary>The total training load: low, high and anaerobic added in that order.</summary>
	[JsonStringEnumMemberName("totalLoad")]
	TotalLoad,

	/// <summary>1 when weight fell this week, 0 when it did not, null without a difference.</summary>
	[JsonStringEnumMemberName("weightLossWeek")]
	WeightLossWeek,

	/// <summary>The average stress.</summary>
	[JsonStringEnumMemberName("stressAvg")]
	StressAvg,

	/// <summary>The step count.</summary>
	[JsonStringEnumMemberName("steps")]
	Steps,
}
