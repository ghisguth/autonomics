using Autonomics.Garmin;
using Autonomics.Garmin.Auth;

namespace Autonomics.ComponentTests;

/// <summary>The Garmin session as the sync sees it: only the stored state is read, and the test sets it.</summary>
internal sealed class FakeGarminSession : IGarminSession
{
	public GarminAuthStatus Status { get; set; } = GarminAuthStatus.Connected;

	public int StateReads { get; private set; }

	public Task<GarminSessionState> GetStateAsync(CancellationToken cancellationToken)
	{
		StateReads++;
		return Task.FromResult(new GarminSessionState(Status, null, null));
	}

	public Task<GarminLoginOutcome> LoginAsync(string password, CancellationToken cancellationToken) => throw new NotSupportedException("The sync never logs in.");

	public Task<GarminLoginOutcome> VerifyMfaAsync(string challengeId, string code, CancellationToken cancellationToken) => throw new NotSupportedException("The sync never verifies MFA.");

	public Task<GarminAccess> GetAccessAsync(CancellationToken cancellationToken) => throw new NotSupportedException("The fake Connect client holds the access.");

	public Task<GarminAccess> RefreshRejectedAsync(string rejectedAccessToken, CancellationToken cancellationToken) => throw new NotSupportedException("The fake Connect client holds the access.");
}
