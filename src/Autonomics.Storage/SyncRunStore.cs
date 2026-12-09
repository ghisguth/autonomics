using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Models;
using Autonomics.Storage.Entities;

using Microsoft.EntityFrameworkCore;

namespace Autonomics.Storage;

/// <summary>EF Core implementation of <see cref="ISyncRunStore"/>.</summary>
public sealed class SyncRunStore : ISyncRunStore
{
	private readonly IDbContextFactory<AutonomicsDbContext> _contextFactory;
	private readonly TimeProvider _timeProvider;

	/// <summary>Initializes a new instance of the <see cref="SyncRunStore"/> class.</summary>
	/// <param name="contextFactory">Creates contexts over the shared data source.</param>
	/// <param name="timeProvider">The clock.</param>
	public SyncRunStore(IDbContextFactory<AutonomicsDbContext> contextFactory, TimeProvider timeProvider)
	{
		_contextFactory = contextFactory;
		_timeProvider = timeProvider;
	}

	/// <inheritdoc />
	public async Task<SyncRunDto> AddStubRunAsync(SyncTrigger trigger, CancellationToken cancellationToken)
	{
		var now = _timeProvider.GetUtcNow();
		var entity = new SyncRunEntity
		{
			Trigger = WireValues.ToText(trigger),
			Status = WireValues.ToText(SyncRunStatus.Stub),
			StartedAt = now,
			FinishedAt = now,
		};

		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		context.SyncRuns.Add(entity);
		await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
		return ToDto(entity);
	}

	/// <inheritdoc />
	public async Task<IReadOnlyList<SyncRunDto>> RecentAsync(int limit, CancellationToken cancellationToken)
	{
		var take = Math.Clamp(limit, 1, 200);
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var rows = await context.SyncRuns
			.AsNoTracking()
			.OrderByDescending(e => e.Id)
			.Take(take)
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);
		return [.. rows.Select(ToDto)];
	}

	private static SyncRunDto ToDto(SyncRunEntity entity) => new()
	{
		Id = entity.Id,
		Trigger = WireValues.ParseTrigger(entity.Trigger),
		Status = WireValues.ParseStatus(entity.Status),
		StartedAt = entity.StartedAt,
		FinishedAt = entity.FinishedAt,
		DailyUpserts = entity.DailyUpserts,
		ActivitiesAdded = entity.ActivitiesAdded,
		Error = entity.Error,
	};
}
