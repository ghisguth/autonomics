using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Models;
using Autonomics.Storage.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Autonomics.Storage;

/// <summary>EF Core implementation of <see cref="ISyncRunStore"/>.</summary>
public sealed class SyncRunStore : ISyncRunStore
{
	/// <summary>The error of a <c>running</c> row whose process is gone.</summary>
	public const string AbandonedError = "Abandoned";

	/// <summary>The error prefix of a run that stopped on Garmin's 429 (followed by <c> at &lt;step&gt;</c>).</summary>
	public const string RateLimitedError = "RateLimited";

	/// <summary>The error prefix of a run that stopped on a Cloudflare block (followed by <c> at &lt;step&gt;</c>).</summary>
	public const string BlockedError = "Blocked";

	private readonly IDbContextFactory<AutonomicsDbContext> _contextFactory;
	private readonly TimeProvider _timeProvider;
	private readonly string _source;

	/// <summary>Initializes a new instance of the <see cref="SyncRunStore"/> class.</summary>
	/// <param name="contextFactory">Creates contexts over the shared data source.</param>
	/// <param name="timeProvider">The clock.</param>
	/// <param name="source">The source every run is recorded with, and the only one the cursor and the cool-down read.</param>
	public SyncRunStore(IDbContextFactory<AutonomicsDbContext> contextFactory, TimeProvider timeProvider, IOptions<SyncSourceOptions> source)
	{
		ArgumentNullException.ThrowIfNull(source);
		_source = source.Value.Source;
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
			Source = _source,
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

	/// <inheritdoc />
	public async Task<SyncRunDto> StartRunAsync(SyncTrigger trigger, DateOnly windowFrom, DateOnly windowTo, string authStatus, CancellationToken cancellationToken)
	{
		var entity = new SyncRunEntity
		{
			Trigger = WireValues.ToText(trigger),
			Status = WireValues.ToText(SyncRunStatus.Running),
			StartedAt = _timeProvider.GetUtcNow(),
			AuthStatus = authStatus,
			WindowFrom = windowFrom,
			WindowTo = windowTo,
			Source = _source,
		};

		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		context.SyncRuns.Add(entity);
		await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
		return ToDto(entity);
	}

	/// <inheritdoc />
	public async Task<SyncRunDto> FinishRunAsync(long id, SyncRunFinish finish, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(finish);
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var entity = await context.SyncRuns.SingleAsync(e => e.Id == id, cancellationToken).ConfigureAwait(false);
		entity.Status = WireValues.ToText(finish.Status);
		entity.FinishedAt = _timeProvider.GetUtcNow();
		entity.AuthStatus = finish.AuthStatus ?? entity.AuthStatus;
		entity.DailyUpserts = finish.DailyUpserts;
		entity.ActivitiesAdded = finish.ActivitiesAdded;
		entity.Failures = finish.Failures;
		entity.Counts = finish.CountsJson;
		entity.Error = finish.Error;
		await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
		return ToDto(entity);
	}

	/// <inheritdoc />
	public async Task<SyncRunDto> AddSkippedRunAsync(SyncTrigger trigger, string? authStatus, string? reason, CancellationToken cancellationToken)
	{
		var now = _timeProvider.GetUtcNow();
		var entity = new SyncRunEntity
		{
			Trigger = WireValues.ToText(trigger),
			Status = WireValues.ToText(SyncRunStatus.Skipped),
			StartedAt = now,
			FinishedAt = now,
			AuthStatus = authStatus,
			Error = reason,
			Source = _source,
		};

		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		context.SyncRuns.Add(entity);
		await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
		return ToDto(entity);
	}

	/// <inheritdoc />
	public async Task<SyncSuccess?> GetLastSuccessAsync(CancellationToken cancellationToken)
	{
		var succeeded = WireValues.ToText(SyncRunStatus.Succeeded);
		var partial = WireValues.ToText(SyncRunStatus.Partial);
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var row = await context.SyncRuns
			.AsNoTracking()
			.Where(e => e.Source == _source && (e.Status == succeeded || e.Status == partial) && e.WindowTo != null)
			.OrderByDescending(e => e.Id)
			.Select(e => new { e.StartedAt, e.WindowTo })
			.FirstOrDefaultAsync(cancellationToken)
			.ConfigureAwait(false);
		return row is { WindowTo: { } windowTo } ? new SyncSuccess(row.StartedAt, windowTo) : null;
	}

	/// <inheritdoc />
	public async Task<int> AbandonRunningAsync(CancellationToken cancellationToken)
	{
		var running = WireValues.ToText(SyncRunStatus.Running);
		var failed = WireValues.ToText(SyncRunStatus.Failed);
		var now = _timeProvider.GetUtcNow();
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var rows = await context.SyncRuns.Where(e => e.Status == running).ToListAsync(cancellationToken).ConfigureAwait(false);
		foreach (var row in rows)
		{
			row.Status = failed;
			row.Error = AbandonedError;
			row.FinishedAt = now;
		}

		await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
		return rows.Count;
	}

	/// <inheritdoc />
	public async Task<DateTimeOffset?> GetLastStopAsync(CancellationToken cancellationToken)
	{
		var failed = WireValues.ToText(SyncRunStatus.Failed);
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		return await context.SyncRuns
			.AsNoTracking()
			.Where(e => e.Source == _source && e.Status == failed && e.FinishedAt != null && e.Error != null && (e.Error.StartsWith(RateLimitedError) || e.Error.StartsWith(BlockedError)))
			.OrderByDescending(e => e.FinishedAt)
			.Select(e => e.FinishedAt)
			.FirstOrDefaultAsync(cancellationToken)
			.ConfigureAwait(false);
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
