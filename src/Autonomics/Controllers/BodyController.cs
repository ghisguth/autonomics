using System.Threading;
using System.Threading.Tasks;

using Autonomics.Models;
using Autonomics.Storage;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Autonomics.Controllers;

/// <summary>The scale and tape readings of a date range (docs/architecture/API.md §6).</summary>
[ApiController]
[Route("api/body")]
public sealed class BodyController : ControllerBase
{
	private readonly IWellnessStore? _store;

	/// <summary>Initializes a new instance of the <see cref="BodyController"/> class.</summary>
	/// <param name="store">The wellness store, or <see langword="null"/> when no database is configured.</param>
	public BodyController(IWellnessStore? store = null)
	{
		_store = store;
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
}
