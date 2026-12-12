using System;

using Autonomics.Garmin.Auth;

namespace Autonomics.Garmin.Connect;

/// <summary>One request's outcome inside a session: the response (null when no request was sent), the failure it was classified as, and the printable step.</summary>
internal sealed class GarminConnectExchange(string step, GarminResponse? response, GarminFetchFailure? failure) : IDisposable
{
	public GarminResponse? Response { get; } = response;

	public GarminFetchFailure? Failure { get; } = failure;

	/// <summary>Gets the printable facts of the failure, null when the call succeeded or no request was sent.</summary>
	public StepResult? FailureStep => Failure is { } failed ? Describe(Outcome(failed)) : null;

	/// <summary>The step of the response as received, with an outcome the caller chose; null when no request was sent.</summary>
	/// <param name="outcome">The outcome.</param>
	/// <returns>The step, or null.</returns>
	public StepResult? Describe(StepOutcome outcome) => Response?.ToStep(step, outcome);

	public void Dispose() => Response?.Dispose();

	private static StepOutcome Outcome(GarminFetchFailure failure) => failure switch
	{
		GarminFetchFailure.RateLimited => StepOutcome.RateLimited,
		GarminFetchFailure.Blocked => StepOutcome.Blocked,
		GarminFetchFailure.Unauthorized or GarminFetchFailure.Rejected => StepOutcome.Rejected,
		GarminFetchFailure.ServerError or GarminFetchFailure.Outage or GarminFetchFailure.Transport or GarminFetchFailure.Unexpected or GarminFetchFailure.PrivacyProtected => StepOutcome.Unexpected,
		_ => throw new ArgumentOutOfRangeException(nameof(failure), failure, null),
	};
}
