namespace Autonomics.Garmin.Auth;

/// <summary>The outcome of a refresh. The refresh token rotates: the set in <see cref="Refreshed"/> is the only valid one, and losing it forces a new login.</summary>
public abstract record GarminRefreshResult
{
	private GarminRefreshResult()
	{
	}

	/// <summary>The refresh worked; store the new set before any Connect call.</summary>
	/// <param name="Tokens">The rotated tokens.</param>
	public sealed record Refreshed(GarminTokenSet Tokens) : GarminRefreshResult
	{
		public sealed override string ToString() => "Refreshed(tokens hidden)";
	}

	/// <summary>Garmin refused the refresh token (or none was given): the session is over and the user must log in again.</summary>
	/// <param name="Diagnostics">The safe record of the step.</param>
	public sealed record Rejected(StepResult Diagnostics) : GarminRefreshResult;

	/// <summary>The refresh could not be judged (throttle, block, outage, garbled reply): keep the session and retry later.</summary>
	/// <param name="Failure">The reason.</param>
	/// <param name="Diagnostics">The safe record of the step.</param>
	public sealed record Transient(GarminAuthFailure Failure, StepResult Diagnostics) : GarminRefreshResult;
}
