using System.Text.Json.Serialization;

namespace Autonomics.Models;

/// <summary>Which projections <c>POST /api/reprocess</c> rebuilds; each scope also fills its response field.</summary>
[JsonConverter(typeof(StrictJsonStringEnumConverter))]
public enum ReprocessScope
{
	/// <summary>The <c>daily_wellness</c> projection.</summary>
	[JsonStringEnumMemberName("daily")]
	Daily,

	/// <summary>The <c>body_measurements</c> projection.</summary>
	[JsonStringEnumMemberName("body")]
	Body,

	/// <summary>The <c>activities</c> and <c>strength_sets</c> projections.</summary>
	[JsonStringEnumMemberName("activities")]
	Activities,
}
