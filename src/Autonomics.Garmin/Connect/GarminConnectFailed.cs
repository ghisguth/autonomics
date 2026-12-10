using Autonomics.Garmin.Auth;

namespace Autonomics.Garmin.Connect;

/// <summary>The profile call failed.</summary>
/// <param name="Failure">Why.</param>
/// <param name="Step">The printable facts of the request, null when none was sent.</param>
public sealed record GarminConnectFailed(GarminFetchFailure Failure, StepResult? Step) : GarminConnectOpen;
