using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Models;
using Autonomics.Storage;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Autonomics.Controllers;

/// <summary>The user-entered day tags: one tag set per local day, written in full (docs/architecture/API.md §6).</summary>
[ApiController]
[Route("api/day-tags")]
public sealed class DayTagsController : ControllerBase
{
	private readonly IDayTagStore? _store;

	/// <summary>Initializes a new instance of the <see cref="DayTagsController"/> class.</summary>
	/// <param name="store">The day tag store, or <see langword="null"/> when no database is configured.</param>
	public DayTagsController(IDayTagStore? store = null)
	{
		_store = store;
	}

	/// <summary>Returns the days of an inclusive range that have a tag, the tags of each day in enum order.</summary>
	/// <param name="from">The first local day, <c>yyyy-MM-dd</c>.</param>
	/// <param name="to">The last local day, <c>yyyy-MM-dd</c>.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The tagged days, <c>400</c> for a missing, bad or reversed range, or <c>503</c> without a database.</returns>
	[HttpGet]
	[ProducesResponseType<IReadOnlyList<DayTagsDto>>(StatusCodes.Status200OK)]
	[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> GetAsync([FromQuery] string? from, [FromQuery] string? to, CancellationToken cancellationToken)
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

		return Ok(await _store.GetAsync(range.From, range.To, cancellationToken).ConfigureAwait(false));
	}

	/// <summary>Replaces one day's tags in full; an empty list clears the day.</summary>
	/// <param name="date">The local day, <c>yyyy-MM-dd</c>.</param>
	/// <param name="request">The day's new tag set.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The stored set, <c>400</c> for a bad date, a missing <c>tags</c> or a tag outside the enum, or <c>503</c> without a database.</returns>
	[HttpPut("{date}")]
	[ProducesResponseType<DayTagsDto>(StatusCodes.Status200OK)]
	[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> PutAsync([FromRoute] string date, [FromBody] DayTagsRequest? request, CancellationToken cancellationToken)
	{
		if (_store is null)
		{
			return NoDatabase();
		}

		var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
		if (!DateRange.TryParseDay(date, "date", errors, out var day))
		{
			return ValidationProblem(new ValidationProblemDetails(errors));
		}

		DateRange.CheckSupported(day, "date", errors);
		if (request?.Tags is null)
		{
			errors["tags"] = ["Is required."];
			return ValidationProblem(new ValidationProblemDetails(errors));
		}

		// JsonStringEnumConverter also accepts a bare number, so a value outside the enum still has to be refused.
		if (request.Tags.Any(tag => !Enum.IsDefined(tag)))
		{
			errors["tags"] = ["Must list only illness, travel, alcohol, injury, race or fast."];
		}

		if (errors.Count > 0)
		{
			return ValidationProblem(new ValidationProblemDetails(errors));
		}

		return Ok(await _store.ReplaceAsync(day, request.Tags, cancellationToken).ConfigureAwait(false));
	}

	private ObjectResult NoDatabase() => Problem(title: "No database is configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
}
