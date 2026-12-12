using System.Threading;
using System.Threading.Tasks;

using Autonomics.Analytics.Activities;
using Autonomics.Models;
using Autonomics.Storage;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Autonomics.Controllers;

/// <summary>Every activity of a date range with its detail (docs/architecture/API.md §6).</summary>
[ApiController]
[Route("api/activities")]
public sealed class ActivitiesController : ControllerBase
{
	private readonly IActivityStore? _store;

	/// <summary>Initializes a new instance of the <see cref="ActivitiesController"/> class.</summary>
	/// <param name="store">The activity store, or <see langword="null"/> when no database is configured.</param>
	public ActivitiesController(IActivityStore? store = null)
	{
		_store = store;
	}

	/// <summary>Lists every projected activity (run, strength, swim, other) of an inclusive range, oldest first. No activity name is returned.</summary>
	/// <param name="from">The first local day, <c>yyyy-MM-dd</c>.</param>
	/// <param name="to">The last local day, <c>yyyy-MM-dd</c>.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The activities, <c>400</c> for a missing, bad, reversed or too long range, or <c>503</c> without a database.</returns>
	[HttpGet]
	[ProducesResponseType<ActivitiesResponse>(StatusCodes.Status200OK)]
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

		var activities = await _store.GetActivitiesAsync(range.From, range.To, cancellationToken).ConfigureAwait(false);
		return Ok(ActivityList.Calculate(range.From, range.To, activities));
	}
}
