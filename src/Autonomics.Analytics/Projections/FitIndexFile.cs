using System.Collections.Generic;

using Autonomics.Models;

namespace Autonomics.Analytics.Projections;

/// <summary>A parsed FitIndex CSV.</summary>
/// <param name="Kind">The kind the header selects.</param>
/// <param name="Readings">Every data row in file order, identical rows included.</param>
public sealed record FitIndexFile(FitIndexKind Kind, IReadOnlyList<FitIndexReading> Readings);
