using System.Text.Json.Serialization;

namespace Autonomics.Models;

/// <summary>Which projections <c>POST /api/reprocess</c> rebuilds; later milestones add <c>body</c> and <c>activities</c>.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ReprocessScope
{
	/// <summary>The <c>daily_wellness</c> projection.</summary>
	[JsonStringEnumMemberName("daily")]
	Daily,
}
