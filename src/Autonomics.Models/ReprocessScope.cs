using System.Text.Json.Serialization;

namespace Autonomics.Models;

/// <summary>Which projections <c>POST /api/reprocess</c> rebuilds; a later milestone adds <c>activities</c>.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ReprocessScope
{
	/// <summary>The <c>daily_wellness</c> projection.</summary>
	[JsonStringEnumMemberName("daily")]
	Daily,

	/// <summary>The <c>body_measurements</c> projection.</summary>
	[JsonStringEnumMemberName("body")]
	Body,
}
