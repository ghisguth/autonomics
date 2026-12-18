using System;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Analytics.Rollups;
using Autonomics.Models;
using Autonomics.ReadModels;
using Autonomics.Storage;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Autonomics.Controllers;

/// <summary>The executive summary and the Monday-week rollups of a date range (docs/architecture/API.md §6).</summary>
[ApiController]
[Route("api")]
public sealed class RollupsController : ControllerBase
{
	private readonly TimeProvider _time;
	private readonly LocalCalendar _calendar;
	private readonly IRollupStore? _store;
	private readonly IRunComparisonStore? _runs;
	private readonly ISettingsStore? _settings;

	/// <summary>Initializes a new instance of the <see cref="RollupsController"/> class.</summary>
	/// <param name="time">The clock.</param>
	/// <param name="calendar">The calendar; "today" is a day in its configured zone.</param>
	/// <param name="store">The rollup store, or <see langword="null"/> when no database is configured.</param>
	/// <param name="runs">The run store, or <see langword="null"/> when no database is configured.</param>
	/// <param name="settings">The settings store that holds the weekly template, or <see langword="null"/> when no database is configured.</param>
	public RollupsController(TimeProvider time, LocalCalendar calendar, IRollupStore? store = null, IRunComparisonStore? runs = null, ISettingsStore? settings = null)
	{
		_time = time;
		_calendar = calendar;
		_store = store;
		_runs = runs;
		_settings = settings;
	}

	/// <summary>Returns the key numbers of an inclusive range.</summary>
	/// <param name="from">The first local day, <c>yyyy-MM-dd</c>.</param>
	/// <param name="to">The last local day, <c>yyyy-MM-dd</c>.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The summary, <c>400</c> for a missing, bad or reversed range, or <c>503</c> without a database.</returns>
	[HttpGet("summary")]
	[ProducesResponseType<SummaryResponse>(StatusCodes.Status200OK)]
	[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> GetSummaryAsync([FromQuery] string? from, [FromQuery] string? to, CancellationToken cancellationToken)
	{
		if (_store is null)
		{
			return NoDatabase();
		}

		var errors = DateRange.TryParse(from, to, out var range);
		if (errors.Count > 0)
		{
			return ValidationProblem(new ValidationProblemDetails(errors));
		}

		var wellness = await _store.GetWellnessAsync(range.From, range.To, cancellationToken).ConfigureAwait(false);
		var activities = await _store.GetActivitiesAsync(range.From, range.To, cancellationToken).ConfigureAwait(false);
		var settings = _settings is null ? null : await _settings.GetAsync(cancellationToken).ConfigureAwait(false);

		// The block calendar is graded on read: the summary shows where the range's last day sits in the user's plan.
		return Ok(SummaryCalculator.Calculate(range.From, range.To, wellness, activities, settings?.TrainingCalendar));
	}

	/// <summary>Returns the Monday-Sunday rollups of every week that overlaps an inclusive range, clipped to it, with the weekly digest of the latest full week.</summary>
	/// <param name="from">The first local day, <c>yyyy-MM-dd</c>.</param>
	/// <param name="to">The last local day, <c>yyyy-MM-dd</c>.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The weeks and the digest, <c>400</c> for a missing, bad or reversed range, or <c>503</c> without a database.</returns>
	[HttpGet("weekly")]
	[ProducesResponseType<WeeklyResponse>(StatusCodes.Status200OK)]
	[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> GetWeeklyAsync([FromQuery] string? from, [FromQuery] string? to, CancellationToken cancellationToken)
	{
		if (_store is null || _runs is null)
		{
			return NoDatabase();
		}

		var errors = DateRange.TryParse(from, to, out var range);
		if (errors.Count > 0)
		{
			return ValidationProblem(new ValidationProblemDetails(errors));
		}

		var wellness = await _store.GetWellnessAsync(range.From, range.To, cancellationToken).ConfigureAwait(false);
		var activities = await _store.GetActivitiesAsync(range.From, range.To, cancellationToken).ConfigureAwait(false);
		var body = await _store.GetBodyAsync(range.From, range.To, cancellationToken).ConfigureAwait(false);
		var runs = await _runs.GetRunsAsync(range.From, range.To, cancellationToken).ConfigureAwait(false);
		var stored = _settings is null ? null : await _settings.GetAsync(cancellationToken).ConfigureAwait(false);

		// The digest and the template judge long runs by the user's own Z2 limits (Amendment 1).
		return Ok(WeeklyRollups.Calculate(range.From, range.To, wellness, activities, body, runs, stored?.RunClassification, stored?.Targets, _calendar.Today(_time)));
	}

	private ObjectResult NoDatabase() => Problem(title: "No database is configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
}
