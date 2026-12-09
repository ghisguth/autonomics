using System.Text.Json.Serialization;

namespace Autonomics.Models;

/// <summary>What started a sync run (<c>sync_runs.trigger</c>).</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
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
}
