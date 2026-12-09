using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Models;
using Autonomics.Storage;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Autonomics.Controllers;

/// <summary>
/// Garmin sync entry points. Bootstrap stub: the internal route records a <c>stub</c> run and logs it; the real sync
/// replaces the body in M2 (docs/architecture/GARMIN.md §4).
/// </summary>
[ApiController]
[Route("api")]
public sealed partial class SyncController : ControllerBase
{
	private readonly ISyncRunStore? _store;
	private readonly ILogger<SyncController> _logger;

	/// <summary>Initializes a new instance of the <see cref="SyncController"/> class.</summary>
	/// <param name="logger">The logger.</param>
	/// <param name="store">The sync history, or <see langword="null"/> when no database is configured.</param>
	public SyncController(ILogger<SyncController> logger, ISyncRunStore? store = null)
	{
		_logger = logger;
		_store = store;
	}

	/// <summary>The CronJob entry point (token-guarded by <c>ApiTokenMiddleware</c>).</summary>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns><c>202</c> with the recorded run, or <c>503</c> without a database.</returns>
	[HttpPost("internal/sync/garmin")]
	[ProducesResponseType<SyncRunDto>(StatusCodes.Status202Accepted)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> TriggerAsync(CancellationToken cancellationToken)
	{
		LogSyncRequested(_logger);
		if (_store is null)
		{
			return Problem(title: "No database is configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
		}

		var run = await _store.AddStubRunAsync(SyncTrigger.Schedule, cancellationToken).ConfigureAwait(false);
		return Accepted(run);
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

	[LoggerMessage(Level = LogLevel.Information, Message = "Garmin sync requested (stub: recorded, Garmin not contacted)")]
	private static partial void LogSyncRequested(ILogger logger);
}
