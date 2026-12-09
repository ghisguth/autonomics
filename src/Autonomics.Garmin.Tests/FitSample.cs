namespace Autonomics.Garmin.Tests;

/// <summary>One synthetic FIT record: seconds since the start, optional heart rate, distance (m), speed (m/s) and power (W).</summary>
internal readonly record struct FitSample(uint Seconds, int? HeartRate = null, float? Distance = null, float? Speed = null, int? Power = null);
