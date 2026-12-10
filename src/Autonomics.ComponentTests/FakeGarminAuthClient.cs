using Autonomics.Garmin.Auth;

namespace Autonomics.ComponentTests;

/// <summary>A Garmin stand-in whose login always succeeds with one fixed token set; nothing else is expected to be called.</summary>
internal sealed class FakeGarminAuthClient(GarminTokenSet tokens) : IGarminAuthClient
{
	public Task<GarminLoginResult> LoginAsync(string email, string password, CancellationToken cancellationToken) =>
		Task.FromResult<GarminLoginResult>(new GarminLoginResult.Connected(tokens));

	public Task<GarminLoginResult> VerifyMfaAsync(string challengeId, string code, CancellationToken cancellationToken) =>
		throw new NotSupportedException("The component tests never verify an MFA code.");

	public Task<GarminRefreshResult> RefreshAsync(GarminTokenSet tokens, CancellationToken cancellationToken) =>
		throw new NotSupportedException("The component tests never refresh.");
}
