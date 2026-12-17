using System.Text.Json.Serialization;

namespace Autonomics.Models;

/// <summary>Which kind of FitIndex CSV a file is (<c>fitindex_uploads.kind</c>, <c>body_measurements.kind</c>); the header decides it.</summary>
[JsonConverter(typeof(StrictJsonStringEnumConverter))]
public enum FitIndexKind
{
	/// <summary>A smart-scale export: weight and body composition.</summary>
	[JsonStringEnumMemberName("scale")]
	Scale,

	/// <summary>A tape-measure export: circumferences.</summary>
	[JsonStringEnumMemberName("tape")]
	Tape,
}
