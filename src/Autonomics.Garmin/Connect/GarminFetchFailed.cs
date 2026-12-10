using Autonomics.Garmin.Auth;

namespace Autonomics.Garmin.Connect;

/// <summary>The call failed.</summary>
/// <typeparam name="T">The payload type.</typeparam>
/// <param name="Failure">Why.</param>
/// <param name="Step">The printable facts of the request, null when no request was sent.</param>
public sealed record GarminFetchFailed<T>(GarminFetchFailure Failure, StepResult? Step) : GarminFetch<T>;
