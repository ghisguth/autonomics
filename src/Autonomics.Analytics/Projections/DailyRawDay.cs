using System;
using System.Collections.Generic;

namespace Autonomics.Analytics.Projections;

/// <summary>One local day of raw Garmin payloads: what a projector reads (the raw layer, never derived data).</summary>
/// <param name="Date">The local calendar day.</param>
/// <param name="Payloads">The JSON text of each endpoint that has a row for the day, by endpoint key.</param>
public sealed record DailyRawDay(DateOnly Date, IReadOnlyDictionary<string, string> Payloads);
