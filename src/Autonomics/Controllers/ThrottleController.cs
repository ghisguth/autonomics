using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Models;
using Autonomics.ReadModels;
using Autonomics.Storage;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Autonomics.Controllers;

/// <summary>The Readiness Throttle: condition, directive and the three signals behind it (docs/architecture/API.md §6). A SPA route: no token.</summary>
[ApiController]
[Route("api/throttle")]
public sealed class ThrottleController : ControllerBase
{
	private readonly TimeProvider _time;
	private readonly LocalCalendar _calendar;
	private readonly ThrottleService? _service;
	private readonly IGarminRawStore? _raw;

	/// <summary>Initializes a new instance of the <see cref="ThrottleController"/> class.</summary>
	/// <param name="time">The clock.</param>
	/// <param name="calendar">The calendar; "today" is a day in its configured zone.</param>
	/// <param name="service">The throttle service, or <see langword="null"/> when no database is configured.</param>
	/// <param name="raw">The Garmin raw store that holds the newest daily day, or <see langword="null"/> when no database is configured.</param>
	public ThrottleController(TimeProvider time, LocalCalendar calendar, ThrottleService? service = null, IGarminRawStore? raw = null)
	{
		_time = time;
		_calendar = calendar;
		_service = service;
		_raw = raw;
	}

	/// <summary>Returns the throttle of one day.</summary>
	/// <param name="date">The local day, <c>yyyy-MM-dd</c>; the current day when absent.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The day, <c>400</c> for a bad date, or <c>503</c> without a database.</returns>
	[HttpGet]
	[ProducesResponseType<ThrottleDayDto>(StatusCodes.Status200OK)]
	[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> GetAsync([FromQuery] string? date, CancellationToken cancellationToken)
	{
		if (_service is null)
		{
			return NoDatabase();
		}

		var day = _calendar.Today(_time);
		if (!string.IsNullOrWhiteSpace(date))
		{
			var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
			if (DateRange.TryParseDay(date, "date", errors, out day))
			{
				DateRange.CheckSupported(day, "date", errors);
			}

			if (errors.Count > 0)
			{
				return ValidationProblem(new ValidationProblemDetails(errors));
			}
		}
		else
		{
			day = LocalCalendar.CurrentDay(day, _raw is null ? null : await _raw.GetNewestDailyDateAsync(cancellationToken).ConfigureAwait(false));
		}

		var days = await _service.GetAsync(day, day, cancellationToken).ConfigureAwait(false);
		return Ok(days[0]);
	}

	/// <summary>Returns the throttle of every day of an inclusive range, ascending.</summary>
	/// <param name="from">The first local day, <c>yyyy-MM-dd</c>.</param>
	/// <param name="to">The last local day, <c>yyyy-MM-dd</c>.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>One entry per calendar day, <c>400</c> for a missing, bad, reversed or too long range, or <c>503</c> without a database.</returns>
	[HttpGet("history")]
	[ProducesResponseType<IReadOnlyList<ThrottleDayDto>>(StatusCodes.Status200OK)]
	[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> GetHistoryAsync([FromQuery] string? from, [FromQuery] string? to, CancellationToken cancellationToken)
	{
		if (_service is null)
		{
			return NoDatabase();
		}

		var errors = DateRange.TryParse(from, to, out var range);
		if (errors.Count == 0)
		{
			DateRange.CheckSupported(range.From, "from", errors);
			DateRange.CheckSupported(range.To, "to", errors);
		}

		if (errors.Count > 0)
		{
			return ValidationProblem(new ValidationProblemDetails(errors));
		}

		return Ok(await _service.GetAsync(range.From, range.To, cancellationToken).ConfigureAwait(false));
	}

	private ObjectResult NoDatabase() => Problem(title: "No database is configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
}
