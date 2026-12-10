using System;

namespace Autonomics.Analytics;

/// <summary>The daily wellness cells the Readiness Throttle reads, for one calendar day. A missing cell is <see langword="null"/>, never 0.</summary>
/// <param name="Date">The local day.</param>
/// <param name="HrvLastNightMs">Last night's HRV in milliseconds.</param>
/// <param name="HrvStatus">Garmin's HRV status text (<c>BALANCED</c>, <c>LOW</c>, <c>UNBALANCED</c>, <c>POOR</c>, <c>NONE</c>).</param>
/// <param name="SleepScore">The sleep score.</param>
/// <param name="ReadinessScore">The training readiness score.</param>
/// <param name="SleepS">Last night's total sleep duration in seconds.</param>
public sealed record ThrottleDay(DateOnly Date, double? HrvLastNightMs = null, string? HrvStatus = null, double? SleepScore = null, double? ReadinessScore = null, int? SleepS = null);
