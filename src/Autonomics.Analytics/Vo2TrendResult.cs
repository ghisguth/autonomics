using System.Collections.Generic;

namespace Autonomics.Analytics;

/// <summary>The whole-history trend, unrounded.</summary>
/// <param name="Days">One entry per calendar day from the first to the last reading.</param>
/// <param name="Phases">The phases, oldest first, covering every day.</param>
public sealed record Vo2TrendResult(IReadOnlyList<Vo2TrendDay> Days, IReadOnlyList<Vo2TrendPhase> Phases);
