namespace Autonomics.Analytics.Hypotheses;

/// <summary>The weekly series a hypothesis predicts from or onto; a <c>Change</c> member is the first difference.</summary>
public enum HypothesisSeries
{
	/// <summary>The week-over-week change of the VO2 max.</summary>
	Vo2MaxChange,

	/// <summary>The week-over-week change of the lean ratio (1 − body fat / 100).</summary>
	LeanRatioChange,

	/// <summary>The sleep score.</summary>
	SleepScore,

	/// <summary>The last-night HRV in ms.</summary>
	HrvLastNight,

	/// <summary>The high aerobic load.</summary>
	LoadAerobicHigh,

	/// <summary>The anaerobic load.</summary>
	LoadAnaerobic,

	/// <summary>The acute:chronic workload ratio.</summary>
	Acwr,

	/// <summary>The week-over-week change of the resting heart rate.</summary>
	RestingHrChange,

	/// <summary>The week-over-week change of the last-night HRV.</summary>
	HrvChange,

	/// <summary>The total training load: low, high and anaerobic added in that order.</summary>
	TotalLoad,

	/// <summary>1 when weight fell this week, 0 when it did not, null without a difference.</summary>
	WeightLossWeek,

	/// <summary>The average stress.</summary>
	StressAvg,

	/// <summary>The step count.</summary>
	Steps,
}
