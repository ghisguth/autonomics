namespace Autonomics.Garmin.Fit;

/// <summary>The session fields the rules read.</summary>
internal readonly record struct FitSession(int? AvgHeartRate, int? AvgPower, bool IsTreadmill);
