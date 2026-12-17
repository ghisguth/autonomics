using System.Text.Json.Serialization;

namespace Autonomics.Models;

/// <summary>Where the smoothed weight stands against the target band (docs/architecture/ANALYTICS.md §11).</summary>
[JsonConverter(typeof(StrictJsonStringEnumConverter))]
public enum WeightBandPosition
{
	/// <summary>No band or no trend to place.</summary>
	[JsonStringEnumMemberName("unknown")]
	Unknown,

	/// <summary>Below the band.</summary>
	[JsonStringEnumMemberName("below")]
	Below,

	/// <summary>Inside the band.</summary>
	[JsonStringEnumMemberName("inBand")]
	InBand,

	/// <summary>Above the band.</summary>
	[JsonStringEnumMemberName("above")]
	Above,
}
