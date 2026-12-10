using System.Threading;
using System.Threading.Tasks;

namespace Autonomics.Garmin.Auth;

/// <summary>Garmin's DI-OAuth2 login for the one user: mobile SSO, MFA, the service-ticket exchange and the rotating refresh. It stores nothing; the caller persists every returned <see cref="GarminTokenSet"/>.</summary>
public interface IGarminAuthClient
{
	/// <summary>Logs in with the e-mail and password. The password is used for this one call and never kept.</summary>
	/// <param name="email">The Garmin account e-mail.</param>
	/// <param name="password">The password.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>Connected with the tokens, MfaRequired with a challenge, or Failed.</returns>
	Task<GarminLoginResult> LoginAsync(string email, string password, CancellationToken cancellationToken);

	/// <summary>Answers an MFA challenge once. A wrong code ends the challenge; the user logs in again.</summary>
	/// <param name="challengeId">The id from <see cref="GarminLoginResult.MfaRequired"/>.</param>
	/// <param name="code">The code the user typed.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>Connected with the tokens, or Failed (MfaExpired when the challenge is unknown, used or expired).</returns>
	Task<GarminLoginResult> VerifyMfaAsync(string challengeId, string code, CancellationToken cancellationToken);

	/// <summary>Trades the refresh token for a new set. Two refreshes of one set must not race: the second is rejected.</summary>
	/// <param name="tokens">The current set.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>Refreshed with the rotated set, Rejected (log in again) or Transient (try later).</returns>
	Task<GarminRefreshResult> RefreshAsync(GarminTokenSet tokens, CancellationToken cancellationToken);
}
