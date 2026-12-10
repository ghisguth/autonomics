using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Models;
using Autonomics.Storage;

using Microsoft.EntityFrameworkCore;

namespace Autonomics.Projections;

/// <summary>
/// Runs the projection a reprocess request names, or every registered projection in scope order, in one main-database transaction: either every
/// requested derived table is replaced, all with the same <c>projected_at</c>, or none is.
/// </summary>
public sealed class ReprocessService
{
	private readonly IDbContextFactory<AutonomicsDbContext> _contextFactory;
	private readonly TimeProvider _timeProvider;
	private readonly IReadOnlyList<IProjection> _projections;

	/// <summary>Initializes a new instance of the <see cref="ReprocessService"/> class.</summary>
	/// <param name="contextFactory">Creates the context the run's transaction lives on.</param>
	/// <param name="timeProvider">The clock that stamps <c>projected_at</c>.</param>
	/// <param name="projections">Every registered projection.</param>
	public ReprocessService(IDbContextFactory<AutonomicsDbContext> contextFactory, TimeProvider timeProvider, IEnumerable<IProjection> projections)
	{
		ArgumentNullException.ThrowIfNull(contextFactory);
		ArgumentNullException.ThrowIfNull(timeProvider);
		ArgumentNullException.ThrowIfNull(projections);
		_contextFactory = contextFactory;
		_timeProvider = timeProvider;
		_projections = [.. projections.OrderBy(p => p.Scope)];
	}

	/// <summary>Rebuilds the requested projections over the requested range.</summary>
	/// <param name="request">The request; the caller has validated it.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The range and the rows written per projection.</returns>
	/// <exception cref="ProjectionIntegrityException">A stored upload or FIT file cannot be used; nothing is written.</exception>
	public async Task<ReprocessResponse> RunAsync(ReprocessRequest request, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(request);
		var selected = _projections.Where(p => request.Scope is null || request.Scope == p.Scope).ToList();
		int? dailyWellnessRows = null;
		int? bodyMeasurementRows = null;
		int? activityRows = null;

		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

		// Every lock comes first, in scope order for every run, so a scoped and an unscoped run cannot deadlock; the raw rows are read only afterwards,
		// so a run that waited sees what the one it waited for committed.
		foreach (var projection in selected)
		{
			await LockAsync(context, projection.Scope, cancellationToken).ConfigureAwait(false);
		}

		var projectedAt = _timeProvider.GetUtcNow();
		foreach (var projection in selected)
		{
			var written = await projection.ReprocessAsync(context, request.From, request.To, projectedAt, cancellationToken).ConfigureAwait(false);
			context.ChangeTracker.Clear();
			if (projection.Scope == ReprocessScope.Daily)
			{
				dailyWellnessRows = written;
			}
			else if (projection.Scope == ReprocessScope.Body)
			{
				bodyMeasurementRows = written;
			}
			else if (projection.Scope == ReprocessScope.Activities)
			{
				activityRows = written;
			}
		}

		await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
		return new ReprocessResponse { From = request.From, To = request.To, DailyWellnessRows = dailyWellnessRows, BodyMeasurementRows = bodyMeasurementRows, ActivityRows = activityRows };
	}

	private static Task<int> LockAsync(AutonomicsDbContext context, ReprocessScope scope, CancellationToken cancellationToken) => scope switch
	{
		ReprocessScope.Daily => context.Database.ExecuteSqlRawAsync("LOCK TABLE daily_wellness IN SHARE ROW EXCLUSIVE MODE", cancellationToken),
		ReprocessScope.Body => context.Database.ExecuteSqlRawAsync("LOCK TABLE body_measurements IN SHARE ROW EXCLUSIVE MODE", cancellationToken),
		ReprocessScope.Activities => context.Database.ExecuteSqlRawAsync("LOCK TABLE activities, strength_sets IN SHARE ROW EXCLUSIVE MODE", cancellationToken),
		_ => throw new ArgumentOutOfRangeException(nameof(scope), scope, "Unknown reprocess scope."),
	};
}
