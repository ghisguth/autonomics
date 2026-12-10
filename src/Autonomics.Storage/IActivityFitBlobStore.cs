using System.Threading;
using System.Threading.Tasks;

namespace Autonomics.Storage;

/// <summary>Stores the original FIT zips in the blob database (<c>activity_fit_blobs</c>).</summary>
public interface IActivityFitBlobStore
{
	/// <summary>Reads the hash of a stored zip.</summary>
	/// <param name="activityId">The activity id.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The sha256 in lower-case hex, or <see langword="null"/> when no blob is stored.</returns>
	Task<string?> GetSha256Async(long activityId, CancellationToken cancellationToken);

	/// <summary>Stores a zip when none is stored for the activity; a stored blob is never replaced. A new blob carries the configured sync source (<c>sync</c> or <c>mock</c>).</summary>
	/// <param name="activityId">The activity id.</param>
	/// <param name="zipBytes">The zip, as Garmin sent it.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The sha256 (lower-case hex) of the blob that is stored afterwards.</returns>
	Task<string> AddAsync(long activityId, byte[] zipBytes, CancellationToken cancellationToken);
}
