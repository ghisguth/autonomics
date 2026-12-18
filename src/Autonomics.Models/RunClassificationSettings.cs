using System.Collections.Generic;

namespace Autonomics.Models;

/// <summary>The run-classification settings (stored in <c>app_settings.run_classification</c>).</summary>
public sealed class RunClassificationSettings
{
	/// <summary>Gets the heart rate above which an outdoor running sample counts as cadence lock (valid 100 to 250).</summary>
	public int CadenceLockHrBpm { get; init; } = 162;

	/// <summary>Gets the pace in seconds per kilometre slower than which an outdoor running sample counts as cadence lock (valid 180 to 900; 390 is 6:30/km).</summary>
	public int CadenceLockPaceSPerKm { get; init; } = 390;

	/// <summary>Gets the average heart rate above which a planned long Z2 run is flagged as not compliant (valid 80 to 220).</summary>
	public int Z2MaxAvgHrBpm { get; init; } = 130;

	/// <summary>Gets the Z4 minutes above which a planned long Z2 run is flagged as not compliant; 0 allows none (valid 0 to 120).</summary>
	public double Z2MaxZ4Min { get; init; } = 5;

	/// <summary>
	/// Gets the ordered rules; the first match wins. Without a saved value the default list applies (docs/architecture/ANALYTICS.md §4):
	/// structured-workout names first, then a long distance, then trail. Name patterns are word-bounded so place names and words such as
	/// "baseline" do not match.
	/// </summary>
	public IReadOnlyList<RunClassificationRule> Rules { get; init; } =
	[
		new() { Name = "Sprint", WorkoutType = WorkoutType.Sprint, NamePattern = @"(?i)\bsprints?\b" },
		new() { Name = "VO2 max", WorkoutType = WorkoutType.Vo2Max, NamePattern = @"(?i)\bvo2" },
		new() { Name = "Intervals", WorkoutType = WorkoutType.Intervals, NamePattern = @"(?i)\b(intervals?|fartlek)\b|\d+x\d+" },
		new() { Name = "Threshold", WorkoutType = WorkoutType.Threshold, NamePattern = @"(?i)\bthreshold\b" },
		new() { Name = "Long run (named)", WorkoutType = WorkoutType.LongZ2, NamePattern = @"(?i)\blong[ -]?run\b" },
		new() { Name = "Base / recovery", WorkoutType = WorkoutType.BaseRecovery, NamePattern = @"(?i)\b(base|recovery)\b" },
		new() { Name = "Long run (>= 18 km)", WorkoutType = WorkoutType.LongZ2, MinDistanceM = 18000 },
		new() { Name = "Trail run", WorkoutType = WorkoutType.Trail, TypeKeys = ["trail_running"] },
	];

	/// <summary>
	/// Gets the ordered long-run route rules; the first rule whose name pattern and elevation band match wins
	/// (docs/architecture/ANALYTICS.md §5). Matched on read when the runs are compared, so a change never reprocesses
	/// activities; only the display name is ever exposed, never the raw activity name. Empty by default.
	/// </summary>
	public IReadOnlyList<RunRouteRule> Routes { get; init; } = [];
}
