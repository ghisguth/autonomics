using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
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

	/// <summary>The error prefix of a run that stopped on an HTML 5xx page without a Cloudflare header: Garmin is down (followed by <c> at &lt;step&gt;</c>).</summary>
	public const string OutageError = "Outage";

	/// <summary>How long Garmin calls stay paused after a run that stopped on a rate limit, a block or an outage (equal to <c>SyncService.CoolDown</c>, locked by a test).</summary>
	public static readonly TimeSpan CoolDown = TimeSpan.FromMinutes(30);

	private static readonly string[] CountSections = ["daily", "profile"];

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
		entity.FailedSteps = finish.FailedStepsJson;
		entity.Error = finish.Error;
		entity.ResumeFrom = finish.ResumeFrom;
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
		var backfill = WireValues.ToText(SyncTrigger.Backfill);
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var row = await context.SyncRuns
			.AsNoTracking()
			.Where(e => e.Source == _source && (e.Status == succeeded || e.Status == partial) && e.WindowTo != null && e.Trigger != backfill)
			.OrderByDescending(e => e.Id)
			.Select(e => new { e.StartedAt, e.WindowTo, e.ResumeFrom })
			.FirstOrDefaultAsync(cancellationToken)
			.ConfigureAwait(false);
		return row is { WindowTo: { } windowTo } ? new SyncSuccess(row.StartedAt, windowTo, row.ResumeFrom) : null;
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
			.Where(e => e.Source == _source && e.Status == failed && e.FinishedAt != null && e.Error != null && (e.Error.StartsWith(RateLimitedError) || e.Error.StartsWith(BlockedError) || e.Error.StartsWith(OutageError)))
			.OrderByDescending(e => e.FinishedAt)
			.Select(e => e.FinishedAt)
			.FirstOrDefaultAsync(cancellationToken)
			.ConfigureAwait(false);
	}

	/// <inheritdoc />
	public async Task<BackfillProgress> GetBackfillProgressAsync(CancellationToken cancellationToken)
	{
		var backfill = WireValues.ToText(SyncTrigger.Backfill);
		var succeeded = WireValues.ToText(SyncRunStatus.Succeeded);
		var partial = WireValues.ToText(SyncRunStatus.Partial);
		var failed = WireValues.ToText(SyncRunStatus.Failed);
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var rows = context.SyncRuns.AsNoTracking().Where(e => e.Source == _source && e.Trigger == backfill && e.WindowFrom != null && e.WindowTo != null);
		var walked = await rows.Where(e => e.Status == succeeded || e.Status == partial).MinAsync(e => e.WindowFrom, cancellationToken).ConfigureAwait(false);
		var newest = await rows
			.Where(e => e.Status == succeeded || e.Status == partial || e.Status == failed)
			.OrderByDescending(e => e.Id)
			.Select(e => new { e.Status, e.WindowTo })
			.FirstOrDefaultAsync(cancellationToken)
			.ConfigureAwait(false);

		// The durable retry: the newest partial backfill row's resume range, when no later same-source backfill run's window already covers it.
		var pendingRow = await rows
			.Where(e => e.Status == partial && e.ResumeFrom != null)
			.OrderByDescending(e => e.Id)
			.Select(e => new { e.Id, e.ResumeFrom, e.WindowTo })
			.FirstOrDefaultAsync(cancellationToken)
			.ConfigureAwait(false);
		BackfillPendingRetry? pendingRetry = null;
		if (pendingRow is { ResumeFrom: { } resumeFrom, WindowTo: { } windowTo })
		{
			var covered = await rows
				.Where(e => e.Id > pendingRow.Id && e.WindowFrom <= resumeFrom && e.WindowTo >= windowTo)
				.AnyAsync(cancellationToken)
				.ConfigureAwait(false);
			if (!covered)
			{
				pendingRetry = new BackfillPendingRetry(resumeFrom, windowTo);
			}
		}

		return new BackfillProgress(walked, newest is { } row && row.Status == failed ? row.WindowTo : null, pendingRetry);
	}

	private static List<SyncFailedEndpointDto> ParseFailedEndpoints(string counts)
	{
		try
		{
			if (JsonNode.Parse(counts) is not JsonObject root)
			{
				return [];
			}

			var found = new List<SyncFailedEndpointDto>();
			foreach (var section in CountSections)
			{
				if (root[section] is not JsonObject endpoints)
				{
					continue;
				}

				foreach (var (name, node) in endpoints.OrderBy(p => p.Key, StringComparer.Ordinal))
				{
					if (FailedOf(node) is { } failed and > 0)
					{
						found.Add(new SyncFailedEndpointDto { Section = section, Name = name, Failed = failed });
					}
				}
			}

			if (root["activities"] is { } activities && FailedOf(activities) is { } activityFailures and > 0)
			{
				found.Add(new SyncFailedEndpointDto { Section = "activities", Name = "activities", Failed = activityFailures });
			}

			return found;
		}
		catch (Exception ex) when (ex is System.Text.Json.JsonException or InvalidOperationException or FormatException or OverflowException)
		{
			return [];
		}
	}

	private static int? FailedOf(JsonNode? node) => node is JsonObject { } counts && counts["failed"] is JsonValue value && value.TryGetValue<int>(out var failed) ? failed : null;

	// Tolerant like ParseFailedEndpoints: an element without a string endpoint and kind is skipped; an unreadable day or status reads as null.
	private static List<SyncFailedStepDto> ParseFailedSteps(string failedSteps)
	{
		try
		{
			if (JsonNode.Parse(failedSteps) is not JsonArray steps)
			{
				return [];
			}

			var found = new List<SyncFailedStepDto>();
			foreach (var node in steps)
			{
				if (node is JsonObject step && TextOf(step["endpoint"]) is { } endpoint && TextOf(step["kind"]) is { } kind)
				{
					DateOnly? day = TextOf(step["day"]) is { } text && DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : null;
					int? status = step["status"] is JsonValue value && value.TryGetValue<int>(out var code) ? code : null;
					found.Add(new SyncFailedStepDto { Endpoint = endpoint, Day = day, Kind = kind, Status = status });
				}
			}

			return found;
		}
		catch (Exception ex) when (ex is System.Text.Json.JsonException or InvalidOperationException or FormatException or OverflowException)
		{
			return [];
		}
	}

	private static string? TextOf(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

	private SyncRunDto ToDto(SyncRunEntity entity) => new()
	{
		Id = entity.Id,
		Trigger = WireValues.ParseTrigger(entity.Trigger),
		Status = WireValues.ParseStatus(entity.Status),
		StartedAt = entity.StartedAt,
		FinishedAt = entity.FinishedAt,
		DailyUpserts = entity.DailyUpserts,
		ActivitiesAdded = entity.ActivitiesAdded,
		Error = entity.Error,
		WindowFrom = entity.WindowFrom,
		WindowTo = entity.WindowTo,
		ResumeFrom = entity.ResumeFrom,
		Failures = entity.Failures,
		FailedEndpoints = ParseFailedEndpoints(entity.Counts),
		FailedSteps = ParseFailedSteps(entity.FailedSteps),
		CoolDownUntil = StartsCoolDown(entity) ? entity.FinishedAt + CoolDown : null,
	};

	/// <summary>The in-memory twin of the <see cref="GetLastStopAsync"/> predicate; a component test keeps the two in step.</summary>
	private bool StartsCoolDown(SyncRunEntity entity) =>
		entity.Source == _source
		&& entity.Status == WireValues.ToText(SyncRunStatus.Failed)
		&& entity.FinishedAt != null
		&& entity.Error != null
		&& (entity.Error.StartsWith(RateLimitedError, StringComparison.Ordinal) || entity.Error.StartsWith(BlockedError, StringComparison.Ordinal) || entity.Error.StartsWith(OutageError, StringComparison.Ordinal));
}
