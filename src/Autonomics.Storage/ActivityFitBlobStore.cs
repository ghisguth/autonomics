using System;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Autonomics.Storage;

/// <summary>EF Core implementation of <see cref="IActivityFitBlobStore"/>.</summary>
public sealed class ActivityFitBlobStore : IActivityFitBlobStore
{
	private readonly IDbContextFactory<BlobDbContext> _contextFactory;
	private readonly TimeProvider _timeProvider;
	private readonly string _source;

	/// <summary>Initializes a new instance of the <see cref="ActivityFitBlobStore"/> class.</summary>
	/// <param name="contextFactory">Creates contexts over the blob database.</param>
	/// <param name="timeProvider">The clock.</param>
	/// <param name="source">The source every stored blob carries.</param>
	public ActivityFitBlobStore(IDbContextFactory<BlobDbContext> contextFactory, TimeProvider timeProvider, IOptions<SyncSourceOptions> source)
	{
		ArgumentNullException.ThrowIfNull(source);
		_source = source.Value.Source;
		_contextFactory = contextFactory;
		_timeProvider = timeProvider;
	}

	/// <inheritdoc />
	public async Task<string?> GetSha256Async(long activityId, CancellationToken cancellationToken)
	{
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		return await context.ActivityFitBlobs.AsNoTracking().Where(e => e.ActivityId == activityId).Select(e => e.Sha256).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
	}

	/// <inheritdoc />
	public async Task<string> AddAsync(long activityId, byte[] zipBytes, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(zipBytes);
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var sha256 = Convert.ToHexStringLower(SHA256.HashData(zipBytes));
		var createdAt = _timeProvider.GetUtcNow();

		// The first blob wins, also against a concurrent writer: the conflict on the primary key is absorbed here, never raised.
		await context.Database.ExecuteSqlAsync($"INSERT INTO activity_fit_blobs (activity_id, sha256, zip_bytes, created_at, source) VALUES ({activityId}, {sha256}, {zipBytes}, {createdAt}, {_source}) ON CONFLICT (activity_id) DO NOTHING", cancellationToken).ConfigureAwait(false);
		return await context.ActivityFitBlobs.AsNoTracking().Where(e => e.ActivityId == activityId).Select(e => e.Sha256).FirstAsync(cancellationToken).ConfigureAwait(false);
	}
}
