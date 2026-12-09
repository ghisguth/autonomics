namespace Autonomics.Garmin.Tests;

/// <summary>One synthetic FIT record: seconds since the start, optional heart rate, distance (m), enhanced speed (m/s), power (W) and plain speed (m/s).</summary>
internal readonly record struct FitSample(uint Seconds, int? HeartRate = null, float? Distance = null, float? Speed = null, int? Power = null, float? PlainSpeed = null);
