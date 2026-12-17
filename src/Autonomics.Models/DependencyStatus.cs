using System.Text.Json.Serialization;

namespace Autonomics.Models;

/// <summary>Reachability of a dependency (a database) as the status endpoint reports it.</summary>
[JsonConverter(typeof(StrictJsonStringEnumConverter))]
public enum DependencyStatus
{
	/// <summary>The dependency is not configured in this environment.</summary>
	[JsonStringEnumMemberName("notConfigured")]
	NotConfigured,

	/// <summary>The dependency answered.</summary>
	[JsonStringEnumMemberName("reachable")]
	Reachable,

	/// <summary>The dependency is configured but did not answer.</summary>
	[JsonStringEnumMemberName("unreachable")]
	Unreachable,
}
