using System.Collections.Generic;

namespace Autonomics.Models;

/// <summary>The VO2 max trend: the 28-day rolling mean, its slope and the improvement, decline and plateau phases (docs/architecture/ANALYTICS.md §9).</summary>
public sealed class Vo2TrendDto
{
	/// <summary>Gets one entry per calendar day of the requested range that lies within the readings, oldest first.</summary>
	public required IReadOnlyList<Vo2TrendDayDto> Days { get; init; }

	/// <summary>Gets the phases of the whole history that overlap the requested range, unclipped, oldest first.</summary>
	public required IReadOnlyList<Vo2PhaseDto> Phases { get; init; }
}
