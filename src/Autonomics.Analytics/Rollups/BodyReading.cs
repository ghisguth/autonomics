using System;

using Autonomics.Models;

namespace Autonomics.Analytics.Rollups;

/// <summary>One <c>body_measurements</c> row: its place in time and its value columns (the ones its kind does not measure are null).</summary>
/// <param name="Date">The local day of the reading.</param>
/// <param name="MeasuredLocal">The local reading time.</param>
/// <param name="Seq">The tie-break among readings of one second.</param>
/// <param name="Values">The scale and tape value columns.</param>
public sealed record BodyReading(DateOnly Date, DateTime MeasuredLocal, int Seq, WeeklyBodyDto Values);
