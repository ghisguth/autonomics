namespace Autonomics.Garmin.Auth;

/// <summary>The login did not succeed.</summary>
/// <param name="Failure">The reason.</param>
/// <param name="Diagnostics">The safe record of the step that failed (no body, token or ticket).</param>
public sealed record GarminLoginFailed(GarminAuthFailure Failure, StepResult Diagnostics) : GarminLoginResult;
