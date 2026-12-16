using Autonomics.Garmin.Auth;

namespace Autonomics.Garmin.Connect;

/// <summary>The profile call failed.</summary>
/// <param name="Failure">Why.</param>
/// <param name="Step">The printable facts of the request, null when none was sent.</param>
/// <param name="Refresh">The answer to the forced refresh a <c>401</c> on the profile call caused when it was refused, otherwise null.</param>
/// <param name="RequestsSent">The HTTP requests the session sent before the failure, the opening one included.</param>
public sealed record GarminConnectFailed(GarminFetchFailure Failure, StepResult? Step, GarminAccess? Refresh = null, int RequestsSent = 0) : GarminConnectOpen;
