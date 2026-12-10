using System;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Storage.Entities;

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
		var existing = await context.ActivityFitBlobs.AsNoTracking().Where(e => e.ActivityId == activityId).Select(e => e.Sha256).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
		if (existing is not null)
		{
			return existing;
		}

		var sha256 = Convert.ToHexStringLower(SHA256.HashData(zipBytes));
		context.ActivityFitBlobs.Add(new ActivityFitBlobEntity { ActivityId = activityId, Sha256 = sha256, ZipBytes = zipBytes, CreatedAt = _timeProvider.GetUtcNow(), Source = _source });
		await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
		return sha256;
	}
}
