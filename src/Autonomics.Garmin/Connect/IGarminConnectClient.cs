using System.Threading;
using System.Threading.Tasks;

namespace Autonomics.Garmin.Connect;

/// <summary>Opens a per-run Connect session (docs/architecture/GARMIN.md §3).</summary>
public interface IGarminConnectClient
{
	/// <summary>Gets an access token from the Garmin session and reads the social profile (the display name and the profile id), nothing else.</summary>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>Opened, or why not.</returns>
	Task<GarminConnectOpen> OpenAsync(CancellationToken cancellationToken);
}
