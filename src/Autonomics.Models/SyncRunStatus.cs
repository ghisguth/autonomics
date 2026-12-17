using System.Text.Json.Serialization;

namespace Autonomics.Models;

/// <summary>The outcome of a sync run (<c>sync_runs.status</c>).</summary>
[JsonConverter(typeof(StrictJsonStringEnumConverter))]
public enum SyncRunStatus
{
	/// <summary>The run has started and not finished.</summary>
	[JsonStringEnumMemberName("running")]
	Running,

	/// <summary>The run finished without errors.</summary>
	[JsonStringEnumMemberName("succeeded")]
	Succeeded,

	/// <summary>The run reached the end but some calls failed (see <see cref="SyncRunDto.Error"/>); what was fetched is stored.</summary>
	[JsonStringEnumMemberName("partial")]
	Partial,

	/// <summary>The run stopped on an error (recorded in <see cref="SyncRunDto.Error"/>).</summary>
	[JsonStringEnumMemberName("failed")]
	Failed,

	/// <summary>The run did not contact Garmin (authentication not connected, or the cool-down after a rate limit).</summary>
	[JsonStringEnumMemberName("skipped")]
	Skipped,

	/// <summary>Recorded by the bootstrap stub endpoint, before the real sync exists.</summary>
	[JsonStringEnumMemberName("stub")]
	Stub,
}
