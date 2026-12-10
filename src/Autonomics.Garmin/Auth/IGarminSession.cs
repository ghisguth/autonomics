using System.Threading;
using System.Threading.Tasks;

namespace Autonomics.Garmin.Auth;

/// <summary>The one owner of the Garmin session: its status, the login, the MFA step and a fresh access token. Every caller is in this process; it stores the session and serializes every transition.</summary>
public interface IGarminSession
{
	/// <summary>Reads the stored state without contacting Garmin.</summary>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The status, when it last changed and why it is not Connected.</returns>
	Task<GarminSessionState> GetStateAsync(CancellationToken cancellationToken);

	/// <summary>Logs in with the configured e-mail and the given password; the password is used once and never kept.</summary>
	/// <param name="password">The password.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The new status, with the challenge when an MFA code is needed.</returns>
	Task<GarminLoginOutcome> LoginAsync(string password, CancellationToken cancellationToken);

	/// <summary>Answers an MFA challenge once.</summary>
	/// <param name="challengeId">The id from the login outcome.</param>
	/// <param name="code">The code the user typed.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The new status.</returns>
	Task<GarminLoginOutcome> VerifyMfaAsync(string challengeId, string code, CancellationToken cancellationToken);

	/// <summary>Returns an access token that is valid for a Connect call, refreshing it first when it is about to expire.</summary>
	/// <param name="cancellationToken">The cancellation token; it never interrupts a refresh that is already on its way to Garmin.</param>
	/// <returns>Granted with the token, Denied with the status that forbids a sync, or Unavailable for this tick.</returns>
	Task<GarminAccess> GetAccessAsync(CancellationToken cancellationToken);

	/// <summary>Called after Garmin answered 401 to <paramref name="rejectedAccessToken"/>: returns the stored token when it is already a newer one, otherwise refreshes even when the token is not due.</summary>
	/// <param name="rejectedAccessToken">The access token Garmin rejected.</param>
	/// <param name="cancellationToken">The cancellation token; it never interrupts a refresh that is already on its way to Garmin.</param>
	/// <returns>Granted with the token to retry with, Denied (a rejected refresh stores Expired) or Unavailable for this tick.</returns>
	Task<GarminAccess> RefreshRejectedAsync(string rejectedAccessToken, CancellationToken cancellationToken);
}
