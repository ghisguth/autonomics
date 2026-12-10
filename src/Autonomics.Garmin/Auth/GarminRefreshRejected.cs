namespace Autonomics.Garmin.Auth;

/// <summary>Garmin refused the refresh token (or none was given): the session is over and the user must log in again.</summary>
/// <param name="Diagnostics">The safe record of the step.</param>
public sealed record GarminRefreshRejected(StepResult Diagnostics) : GarminRefreshResult;
