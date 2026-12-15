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
	private readonly IGarminRawStore? _raw;

	/// <summary>Initializes a new instance of the <see cref="StatusController"/> class.</summary>
	/// <param name="probe">Probes both databases.</param>
	/// <param name="environment">The hosting environment.</param>
	/// <param name="timeProvider">The clock.</param>
	/// <param name="calendar">The calendar whose zone is reported.</param>
	/// <param name="raw">The Garmin raw store that holds the newest daily day, or <see langword="null"/> when no database is configured.</param>
	public StatusController(IDatabaseProbe probe, IHostEnvironment environment, TimeProvider timeProvider, LocalCalendar calendar, IGarminRawStore? raw = null)
	{
		_probe = probe;
		_environment = environment;
		_timeProvider = timeProvider;
		_calendar = calendar;
		_raw = raw;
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
		DateOnly? newestRawDay = null;
		if (database == DependencyStatus.Reachable && _raw is not null)
		{
			try
			{
				newestRawDay = await _raw.GetNewestDailyDateAsync(cancellationToken).ConfigureAwait(false);
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				// The status never fails on this field: the home day stands until the read works again.
			}
		}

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
			Today = LocalCalendar.CurrentDay(_calendar.DayOf(now), newestRawDay),
			NextScheduledSyncAt = SyncSchedule.NextAfter(now, _calendar.Zone),
		});
	}
}
