using System.Text.Json.Serialization;

namespace Autonomics.Models;

/// <summary>What the fat-free mass says about the cut (docs/architecture/ANALYTICS.md §11).</summary>
[JsonConverter(typeof(StrictJsonStringEnumConverter))]
public enum LeanMassStatus
{
	/// <summary>No fat-free trend to judge.</summary>
	[JsonStringEnumMemberName("unknown")]
	Unknown,

	/// <summary>The cut is not eating lean mass.</summary>
	[JsonStringEnumMemberName("ok")]
	Ok,

	/// <summary>The fat-free trend reaches the floor within the horizon weeks.</summary>
	[JsonStringEnumMemberName("nearFloor")]
	NearFloor,

	/// <summary>At least the share limit of the loss is fat-free mass.</summary>
	[JsonStringEnumMemberName("losingLean")]
	LosingLean,

	/// <summary>The fat-free trend is under the floor.</summary>
	[JsonStringEnumMemberName("belowFloor")]
	BelowFloor,
}
