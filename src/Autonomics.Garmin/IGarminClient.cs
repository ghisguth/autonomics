using System.Threading;
using System.Threading.Tasks;

namespace Autonomics.Garmin;

/// <summary>
/// The Garmin Connect client: authentication state today; login, MFA, token refresh, the daily endpoints, activities
/// and FIT downloads arrive in M2 (docs/architecture/GARMIN.md).
/// </summary>
public interface IGarminClient
{
	/// <summary>Returns the current authentication status without contacting Garmin.</summary>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The status.</returns>
	Task<GarminAuthStatus> GetAuthStatusAsync(CancellationToken cancellationToken);
}
