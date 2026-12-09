using System.Threading;
using System.Threading.Tasks;

namespace Autonomics.Garmin;

/// <summary>The client registered until the real one exists: it never contacts Garmin and reports <see cref="GarminAuthStatus.NotConfigured"/>.</summary>
public sealed class NotConfiguredGarminClient : IGarminClient
{
	/// <inheritdoc />
	public Task<GarminAuthStatus> GetAuthStatusAsync(CancellationToken cancellationToken) =>
		Task.FromResult(GarminAuthStatus.NotConfigured);
}
