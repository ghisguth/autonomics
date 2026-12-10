using System;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Storage.Entities;

using Microsoft.EntityFrameworkCore;

namespace Autonomics.Storage;

/// <summary>EF Core implementation of <see cref="IGarminAuthStore"/>.</summary>
public sealed class GarminAuthStore : IGarminAuthStore
{
	private readonly IDbContextFactory<AutonomicsDbContext> _contextFactory;

	/// <summary>Initializes a new instance of the <see cref="GarminAuthStore"/> class.</summary>
	/// <param name="contextFactory">Creates contexts over the shared data source.</param>
	public GarminAuthStore(IDbContextFactory<AutonomicsDbContext> contextFactory)
	{
		_contextFactory = contextFactory;
	}

	/// <inheritdoc />
	public async Task<GarminAuthStateEntity?> ReadAsync(CancellationToken cancellationToken)
	{
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		return await context.GarminAuthState.AsNoTracking().SingleOrDefaultAsync(e => e.Id == GarminAuthStateEntity.SingleRowId, cancellationToken).ConfigureAwait(false);
	}

	/// <inheritdoc />
	public async Task WriteAsync(GarminAuthStateEntity state, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(state);
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

		// A missing row (an empty in-memory database, a truncated table) is inserted; the migration seeds it in Postgres.
		var row = await context.GarminAuthState.SingleOrDefaultAsync(e => e.Id == GarminAuthStateEntity.SingleRowId, cancellationToken).ConfigureAwait(false);
		if (row is null)
		{
			row = new GarminAuthStateEntity { Status = state.Status };
			context.GarminAuthState.Add(row);
		}

		row.Status = state.Status;
		row.AccessToken = state.AccessToken;
		row.RefreshToken = state.RefreshToken;
		row.ClientId = state.ClientId;
		row.AccessExpiresAt = state.AccessExpiresAt;
		row.LastError = state.LastError;
		row.UpdatedAt = state.UpdatedAt;
		await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
	}
}
