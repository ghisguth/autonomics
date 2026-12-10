namespace Autonomics.Garmin.Auth;

/// <summary>The refresh could not be judged (throttle, block, outage, garbled reply): keep the session and retry later.</summary>
/// <param name="Failure">The reason.</param>
/// <param name="Diagnostics">The safe record of the step.</param>
public sealed record GarminRefreshTransient(GarminAuthFailure Failure, StepResult Diagnostics) : GarminRefreshResult;
