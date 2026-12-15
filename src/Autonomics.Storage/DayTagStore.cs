using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Models;
using Autonomics.Storage.Entities;

using Microsoft.EntityFrameworkCore;

namespace Autonomics.Storage;

/// <summary>EF Core implementation of <see cref="IDayTagStore"/>: the tags are user input, so only this store and the API write them.</summary>
public sealed class DayTagStore : IDayTagStore
{
	private readonly IDbContextFactory<AutonomicsDbContext> _contextFactory;

	/// <summary>Initializes a new instance of the <see cref="DayTagStore"/> class.</summary>
	/// <param name="contextFactory">Creates contexts over the shared data source.</param>
	public DayTagStore(IDbContextFactory<AutonomicsDbContext> contextFactory)
	{
		_contextFactory = contextFactory;
	}

	/// <inheritdoc />
	public async Task<IReadOnlyList<DayTagsDto>> GetAsync(DateOnly firstDay, DateOnly lastDay, CancellationToken cancellationToken)
	{
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var rows = await context.DayTags.AsNoTracking()
			.Where(e => e.Date >= firstDay && e.Date <= lastDay)
			.OrderBy(e => e.Date)
			.Select(e => new { e.Date, e.Tag })
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);

		// GroupBy keeps the first-seen key order, so the days stay ascending by date.
		return [.. rows.GroupBy(e => e.Date).Select(group => new DayTagsDto
		{
			Date = group.Key,
			Tags = [.. group.Select(e => WireValues.ParseDayTag(e.Tag)).OrderBy(tag => (int)tag)],
		})];
	}

	/// <inheritdoc />
	public async Task<DayTagsDto> ReplaceAsync(DateOnly day, IReadOnlyCollection<DayTag> tags, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(tags);
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

		// Full replacement: the day's rows go first, then the distinct tags, so a failed second half never leaves a stale tag.
		await context.DayTags.Where(e => e.Date == day).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
		var ordered = tags.Distinct().OrderBy(tag => (int)tag).ToList();
		if (ordered.Count > 0)
		{
			context.DayTags.AddRange(ordered.Select(tag => new DayTagEntity { Date = day, Tag = WireValues.ToText(tag) }));
			await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
		}

		await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
		return new DayTagsDto { Date = day, Tags = ordered };
	}
}
