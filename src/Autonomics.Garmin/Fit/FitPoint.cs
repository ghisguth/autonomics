namespace Autonomics.Garmin.Fit;

/// <summary>One record message: the timestamp in seconds and the fields the rules read.</summary>
internal readonly record struct FitPoint(uint Seconds, int? HeartRate, double? Distance, double? Speed, int? Power);
