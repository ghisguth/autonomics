using Autonomics.Garmin.Auth;

namespace Autonomics.Garmin.Connect;

/// <summary>What opening a Connect session gives the sync.</summary>
public abstract record GarminConnectOpen
{
	private GarminConnectOpen()
	{
	}

	/// <summary>A session that knows the display name; the sync runs its calls on it.</summary>
	/// <param name="Session">The per-run session.</param>
	public sealed record Opened(IGarminConnectSession Session) : GarminConnectOpen;

	/// <summary>The status forbids contacting Garmin; the sync records a skipped run.</summary>
	/// <param name="Status">Any status but Connected.</param>
	public sealed record Denied(GarminAuthStatus Status) : GarminConnectOpen;

	/// <summary>The session is intact but this tick has no token; the sync records a failed run.</summary>
	/// <param name="Reason">The reason from <see cref="GarminAccess.Unavailable"/>.</param>
	public sealed record Unavailable(string Reason) : GarminConnectOpen;

	/// <summary>The profile call failed.</summary>
	/// <param name="Failure">Why.</param>
	/// <param name="Step">The printable facts of the request, null when none was sent.</param>
	public sealed record Failed(GarminFetchFailure Failure, StepResult? Step) : GarminConnectOpen;
}
