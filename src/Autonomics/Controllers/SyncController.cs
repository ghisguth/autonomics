using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Models;
using Autonomics.Storage;
using Autonomics.Sync;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Autonomics.Controllers;

/// <summary>
/// Garmin sync entry points: the token-guarded CronJob route and "Sync now" both start the real sync in the background
/// (docs/architecture/GARMIN.md §4).
/// </summary>
[ApiController]
[Route("api")]
public sealed partial class SyncController : ControllerBase
{
	private readonly ISyncRunStore? _store;
	private readonly ISyncService? _sync;
	private readonly ILogger<SyncController> _logger;

	/// <summary>Initializes a new instance of the <see cref="SyncController"/> class.</summary>
	/// <param name="logger">The logger.</param>
	/// <param name="store">The sync history, or <see langword="null"/> when no database is configured.</param>
	/// <param name="sync">The sync service, or <see langword="null"/> when no database is configured.</param>
	public SyncController(ILogger<SyncController> logger, ISyncRunStore? store = null, ISyncService? sync = null)
	{
		_logger = logger;
		_store = store;
		_sync = sync;
	}

	/// <summary>The CronJob entry point (token-guarded by <c>ApiTokenMiddleware</c>): starts a scheduled run and answers at once.</summary>
	/// <param name="cancellationToken">The request's token; it ends only this call, never the run.</param>
	/// <returns><c>202</c> with the run for every outcome (running, the run already in progress, or skipped), or <c>503</c> without a database.</returns>
	[HttpPost("internal/sync/garmin")]
	[ProducesResponseType<SyncRunDto>(StatusCodes.Status202Accepted)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> TriggerAsync(CancellationToken cancellationToken)
	{
		if (_sync is null)
		{
			return Problem(title: "No database is configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
		}

		var start = await _sync.StartAsync(SyncTrigger.Schedule, cancellationToken).ConfigureAwait(false);
		var (outcome, run) = start switch
		{
			SyncStarted started => ("started", started.Run),
			SyncAlreadyRunning running => ("already-running", running.Run),
			SyncSkipped skipped => ("skipped", skipped.Run),
			_ => throw new UnreachableException(),
		};
		LogScheduledSync(_logger, outcome, run.Id);
		return Accepted(run);
	}

	/// <summary>"Sync now": starts a manual run in the background.</summary>
	/// <param name="cancellationToken">The request's token; it ends only this call, never the run.</param>
	/// <returns><c>202</c> with the running run, <c>202</c> with the skipped run (not connected, or cooling down), <c>409</c> with the running run when one is already in progress, or <c>503</c> without a database.</returns>
	[HttpPost("sync/garmin")]
	[ProducesResponseType<SyncRunDto>(StatusCodes.Status202Accepted)]
	[ProducesResponseType<SyncRunDto>(StatusCodes.Status409Conflict)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> StartAsync(CancellationToken cancellationToken)
	{
		if (_sync is null)
		{
			return Problem(title: "No database is configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
		}

		var start = await _sync.StartAsync(SyncTrigger.Manual, cancellationToken).ConfigureAwait(false);
		return start switch
		{
			SyncStarted started => Accepted(started.Run),
			SyncAlreadyRunning running => Conflict(running.Run),
			SyncSkipped skipped => Accepted(skipped.Run),
			_ => throw new InvalidOperationException($"Unknown sync start result {start.GetType().Name}."),
		};
	}

	/// <summary>"Backfill history": starts a backfill run with an explicit <c>from</c> day in the background (docs/architecture/GARMIN.md §4).</summary>
	/// <param name="request">The oldest day the backfill may fetch.</param>
	/// <param name="cancellationToken">The request's token; it ends only this call, never the run.</param>
	/// <returns><c>202</c> with the running run, <c>202</c> with the skipped run (not connected, or cooling down), <c>409</c> with the running run when one is already in progress, <c>400</c> problem document when nothing may or need be fetched, or <c>503</c> without a database.</returns>
	[HttpPost("sync/garmin/backfill")]
	[ProducesResponseType<SyncRunDto>(StatusCodes.Status202Accepted)]
	[ProducesResponseType<SyncRunDto>(StatusCodes.Status409Conflict)]
	[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> BackfillAsync([FromBody] SyncBackfillRequest request, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(request);
		if (_sync is null)
		{
			return Problem(title: "No database is configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
		}

		var start = await _sync.StartBackfillAsync(request.From, cancellationToken).ConfigureAwait(false);
		return start switch
		{
			SyncStarted started => Accepted(started.Run),
			SyncAlreadyRunning running => Conflict(running.Run),
			SyncSkipped skipped => Accepted(skipped.Run),
			SyncBackfillRefused refused => Problem(title: refused.Reason, statusCode: StatusCodes.Status400BadRequest),
			_ => throw new InvalidOperationException($"Unknown sync start result {start.GetType().Name}."),
		};
	}

	/// <summary>Returns the most recent sync runs, newest first.</summary>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <param name="limit">How many rows (1–200, default 20).</param>
	/// <returns>The rows, or <c>503</c> without a database.</returns>
	[HttpGet("sync/runs")]
	[ProducesResponseType<IReadOnlyList<SyncRunDto>>(StatusCodes.Status200OK)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> GetRunsAsync(CancellationToken cancellationToken, [FromQuery] int limit = 20)
	{
		if (_store is null)
		{
			return Problem(title: "No database is configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
		}

		var runs = await _store.RecentAsync(limit, cancellationToken).ConfigureAwait(false);
		return Ok(runs);
	}

	[LoggerMessage(Level = LogLevel.Information, Message = "Scheduled Garmin sync {Outcome} (run {RunId})")]
	private static partial void LogScheduledSync(ILogger logger, string outcome, long runId);
}
