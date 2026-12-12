using System;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Models;
using Autonomics.ReadModels;
using Autonomics.Storage;

using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;

namespace Autonomics.Controllers;

/// <summary>What is running, where, and whether its databases answer (<c>GET /api/status</c>).</summary>
[ApiController]
[Route("api/status")]
public sealed class StatusController : ControllerBase
{
	private readonly IDatabaseProbe _probe;
	private readonly IHostEnvironment _environment;
	private readonly TimeProvider _timeProvider;
	private readonly LocalCalendar _calendar;

	/// <summary>Initializes a new instance of the <see cref="StatusController"/> class.</summary>
	/// <param name="probe">Probes both databases.</param>
	/// <param name="environment">The hosting environment.</param>
	/// <param name="timeProvider">The clock.</param>
	/// <param name="calendar">The calendar whose zone is reported.</param>
	public StatusController(IDatabaseProbe probe, IHostEnvironment environment, TimeProvider timeProvider, LocalCalendar calendar)
	{
		_probe = probe;
		_environment = environment;
		_timeProvider = timeProvider;
		_calendar = calendar;
	}

	/// <summary>Returns the application status.</summary>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The status payload.</returns>
	[HttpGet]
	public async Task<ActionResult<StatusResponse>> GetAsync(CancellationToken cancellationToken)
	{
		var database = await _probe.MainAsync(cancellationToken).ConfigureAwait(false);
		var blobDatabase = await _probe.BlobsAsync(cancellationToken).ConfigureAwait(false);
		var now = _timeProvider.GetUtcNow();
		return Ok(new StatusResponse
		{
			Application = "Autonomics",
			Version = AppVersion.Current,
			Commit = AppVersion.Commit,
			Environment = _environment.EnvironmentName,
			ServerTimeUtc = now,
			Database = database,
			BlobDatabase = blobDatabase,
			TimeZone = _calendar.ZoneId,
			NextScheduledSyncAt = SyncSchedule.NextAfter(now, _calendar.Zone),
		});
	}
}
