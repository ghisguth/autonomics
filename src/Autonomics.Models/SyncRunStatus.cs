using System.Text.Json.Serialization;

namespace Autonomics.Models;

/// <summary>The outcome of a sync run (<c>sync_runs.status</c>).</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SyncRunStatus
{
	/// <summary>The run has started and not finished.</summary>
	[JsonStringEnumMemberName("running")]
	Running,

	/// <summary>The run finished without errors.</summary>
	[JsonStringEnumMemberName("succeeded")]
	Succeeded,

	/// <summary>The run stopped on an error (recorded in <see cref="SyncRunDto.Error"/>).</summary>
	[JsonStringEnumMemberName("failed")]
	Failed,

	/// <summary>The run did not contact Garmin (authentication not connected, or another run in progress).</summary>
	[JsonStringEnumMemberName("skipped")]
	Skipped,

	/// <summary>Recorded by the bootstrap stub endpoint, before the real sync exists.</summary>
	[JsonStringEnumMemberName("stub")]
	Stub,
}
