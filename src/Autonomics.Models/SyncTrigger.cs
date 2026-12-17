using System.Text.Json.Serialization;

namespace Autonomics.Models;

/// <summary>What started a sync run (<c>sync_runs.trigger</c>).</summary>
[JsonConverter(typeof(StrictJsonStringEnumConverter))]
public enum SyncTrigger
{
	/// <summary>A scheduled CronJob tick.</summary>
	[JsonStringEnumMemberName("schedule")]
	Schedule,

	/// <summary>"Sync now" from the SPA.</summary>
	[JsonStringEnumMemberName("manual")]
	Manual,

	/// <summary>The catch-up run after a successful re-authentication.</summary>
	[JsonStringEnumMemberName("catchUp")]
	CatchUp,

	/// <summary>A history backfill run (docs/architecture/GARMIN.md section 4).</summary>
	[JsonStringEnumMemberName("backfill")]
	Backfill,
}
