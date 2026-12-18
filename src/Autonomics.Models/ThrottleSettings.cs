using System.Collections.Generic;

namespace Autonomics.Models;

/// <summary>
/// The Readiness Throttle's configuration (stored in <c>app_settings.throttle</c>); the defaults are the rules of
/// docs/architecture/ANALYTICS.md §8. Every evaluation window ends on the judged day, inclusive; the baseline window
/// ends <see cref="BaselineGapDays"/> days before it.
/// </summary>
public sealed class ThrottleSettings
{
	/// <summary>Gets how many of the three signals must be evaluable before a verdict is attempted (1 to 3).</summary>
	public int MinimumSignals { get; init; } = 2;

	/// <summary>Gets how many days the baseline window spans (7 to 365).</summary>
	public int BaselineDays { get; init; } = 60;

	/// <summary>Gets how many days before the judged day the baseline window ends (0 to 365; 0 ends it on the judged day).</summary>
	public int BaselineGapDays { get; init; } = 28;

	/// <summary>Gets the day tags whose days the two baseline windows leave out (each tag at most once; empty leaves every day in).</summary>
	public IReadOnlyList<DayTag> BaselineExcludedTags { get; init; } = [];

	/// <summary>Gets how many daily values the baseline window needs before a baseline exists.</summary>
	public int MinimumBaselineDays { get; init; } = 21;

	/// <summary>Gets how many days the HRV average spans.</summary>
	public int HrvAverageDays { get; init; } = 7;

	/// <summary>Gets how many standard deviations below the baseline the HRV average may fall (0 to 5).</summary>
	public double HrvSdMultiplier { get; init; } = 1.0;

	/// <summary>Gets how many days the HRV status rule looks back.</summary>
	public int HrvStatusDays { get; init; } = 5;

	/// <summary>Gets how many of the status days must be LOW, UNBALANCED or POOR for the status rule to fire.</summary>
	public int HrvStatusMinimumDays { get; init; } = 3;

	/// <summary>Gets how many days the sleep score average spans.</summary>
	public int SleepAverageDays { get; init; } = 3;

	/// <summary>Gets the percentile (strictly between 0 and 100) of the baseline sleep scores the average must not fall below.</summary>
	public double SleepFloorPercentile { get; init; } = 20;

	/// <summary>Gets how many days the readiness average spans.</summary>
	public int ReadinessAverageDays { get; init; } = 3;

	/// <summary>Gets the percentile (strictly between 0 and 100) of the baseline readiness scores the average must not fall below.</summary>
	public double ReadinessFloorPercentile { get; init; } = 20;

	/// <summary>Gets the sleep duration threshold in hours (2 to 10) strictly below which a night counts as short.</summary>
	public double ShortSleepHours { get; init; } = 5.0;

	/// <summary>Gets how many recent nights (1 to 7, ending on the judged day) the short-sleep rule inspects.</summary>
	public int ShortSleepNights { get; init; } = 2;

	/// <summary>Gets how many days back the HRV-falling rule compares the 7-day HRV average against (1 to 30).</summary>
	public int HrvFallingDays { get; init; } = 5;

	/// <summary>Gets how many times the baseline window's standard deviation the 7-day HRV average must fall over that lag (0 to 5).</summary>
	public double HrvFallingSdMultiplier { get; init; } = 0.5;

	/// <summary>
	/// Gets the coach's optional 7-day HRV floor for intervals in milliseconds (1 to 300 when set); <see langword="null"/>
	/// (the default) keeps intervals cleared on a Green day, and a set floor holds them while the HRV average is strictly below it.
	/// </summary>
	public double? HrvIntervalsFloorMs { get; init; }
}
