using System;
using System.Collections.Generic;

namespace Autonomics.Models;

/// <summary>The tags of one local day: user input, never touched by a reprocess (docs/architecture/API.md §6).</summary>
public sealed class DayTagsDto
{
	/// <summary>Gets the local day.</summary>
	public required DateOnly Date { get; init; }

	/// <summary>Gets the day's tags, in enum order.</summary>
	public required IReadOnlyList<DayTag> Tags { get; init; }
}
