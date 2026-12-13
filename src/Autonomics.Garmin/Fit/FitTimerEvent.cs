namespace Autonomics.Garmin.Fit;

/// <summary>One timer event: the timestamp in seconds and whether the timer runs from then on.</summary>
internal readonly record struct FitTimerEvent(uint Seconds, bool Running);
