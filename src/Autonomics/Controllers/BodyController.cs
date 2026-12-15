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

/// <summary>The scale and tape readings of a date range and the goal and cut tracker verdict (docs/architecture/API.md §6).</summary>
[ApiController]
[Route("api/body")]
public sealed class BodyController : ControllerBase
{
	private readonly IWellnessStore? _store;
	private readonly BodyGoalService? _goal;

	/// <summary>Initializes a new instance of the <see cref="BodyController"/> class.</summary>
	/// <param name="store">The wellness store, or <see langword="null"/> when no database is configured.</param>
	/// <param name="goal">The goal service, or <see langword="null"/> when no database is configured.</param>
	public BodyController(IWellnessStore? store = null, BodyGoalService? goal = null)
	{
		_store = store;
		_goal = goal;
	}

	/// <summary>Returns every reading of an inclusive range, ordered by measurement time, kind and sequence.</summary>
	/// <param name="from">The first local day, <c>yyyy-MM-dd</c>.</param>
	/// <param name="to">The last local day, <c>yyyy-MM-dd</c>.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The readings, <c>400</c> for a missing, bad or reversed range, or <c>503</c> without a database.</returns>
	[HttpGet]
	[ProducesResponseType<BodyMeasurementDto[]>(StatusCodes.Status200OK)]
	[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> GetAsync([FromQuery] string? from, [FromQuery] string? to, CancellationToken cancellationToken)
	{
		if (_store is null)
		{
			return Problem(title: "No database is configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
		}

		var errors = DateRange.TryParse(from, to, out var range);
		if (errors.Count > 0)
		{
			return ValidationProblem(new ValidationProblemDetails(errors));
		}

		return Ok(await _store.GetBodyAsync(range.From, range.To, cancellationToken).ConfigureAwait(false));
	}

	/// <summary>Returns the date of the most recent reading of one kind, or a null date when the kind has no reading at all.</summary>
	/// <param name="kind">The reading kind: <c>scale</c> or <c>tape</c>.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The answer, <c>400</c> for a missing or unknown kind, or <c>503</c> without a database.</returns>
	[HttpGet("last")]
	[ProducesResponseType<BodyLastDto>(StatusCodes.Status200OK)]
	[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> GetLastAsync([FromQuery] string? kind, CancellationToken cancellationToken)
	{
		if (_store is null)
		{
			return Problem(title: "No database is configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
		}

		var scale = WireValues.ToText(FitIndexKind.Scale);
		var tape = WireValues.ToText(FitIndexKind.Tape);
		if (kind != scale && kind != tape)
		{
			return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]> { ["kind"] = [$"The kind must be {scale} or {tape}."] }));
		}

		var fitKind = kind == scale ? FitIndexKind.Scale : FitIndexKind.Tape;
		return Ok(await _store.GetBodyLastAsync(fitKind, cancellationToken).ConfigureAwait(false));
	}

	/// <summary>Returns the goal and cut tracker verdict as of one date: the smoothed weight against the target band and the fat-free mass against the lean-mass floor.</summary>
	/// <param name="date">The date the verdict is as of, <c>yyyy-MM-dd</c>.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The verdict, <c>400</c> for a missing or bad date, or <c>503</c> without a database.</returns>
	[HttpGet("goal")]
	[ProducesResponseType<BodyGoalDto>(StatusCodes.Status200OK)]
	[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> GetGoalAsync([FromQuery] string? date, CancellationToken cancellationToken)
	{
		if (_goal is null)
		{
			return Problem(title: "No database is configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
		}

		var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
		if (!DateRange.TryParseDay(date, "date", errors, out var day))
		{
			return ValidationProblem(new ValidationProblemDetails(errors));
		}

		DateRange.CheckSupported(day, "date", errors);
		if (errors.Count > 0)
		{
			return ValidationProblem(new ValidationProblemDetails(errors));
		}

		return Ok(await _goal.GetAsync(day, cancellationToken).ConfigureAwait(false));
	}
}
