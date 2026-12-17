using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Models;
using Autonomics.Projections;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Autonomics.Controllers;

/// <summary>Rebuilds derived tables from the raw layer (docs/architecture/API.md §5). A SPA route: no token.</summary>
[ApiController]
[Route("api/reprocess")]
public sealed class ReprocessController : ControllerBase
{
	/// <summary>The problem <c>type</c> of a stored upload or FIT file that cannot be used by a projection.</summary>
	public const string IntegrityProblemType = "urn:autonomics:problem:reprocess-integrity";

	private const int FirstYear = 1900;
	private const int LastYear = 2200;

	private readonly ReprocessService? _service;

	/// <summary>Initializes a new instance of the <see cref="ReprocessController"/> class.</summary>
	/// <param name="service">The reprocess service, or <see langword="null"/> when no database is configured.</param>
	public ReprocessController(ReprocessService? service = null)
	{
		_service = service;
	}

	/// <summary>Rebuilds the requested projections over the requested range; replaces what was there and gives identical rows for unchanged raw data.</summary>
	/// <param name="request">The scope and range; an empty body or <c>{}</c> rebuilds everything.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The range and the rows written, <c>400</c> for an unknown scope, a range that ends before it starts or a year outside 1900-2200, <c>500</c> naming the upload or activity whose stored file cannot be used (nothing is written), or <c>503</c> without a database.</returns>
	[HttpPost]
	[ProducesResponseType<ReprocessResponse>(StatusCodes.Status200OK)]
	[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
	[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> PostAsync([FromBody] ReprocessRequest? request, CancellationToken cancellationToken)
	{
		if (_service is null)
		{
			return Problem(title: "No database is configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
		}

		request ??= new ReprocessRequest();
		var errors = Validate(request);
		if (errors.Count > 0)
		{
			return ValidationProblem(new ValidationProblemDetails(errors));
		}

		try
		{
			return Ok(await _service.RunAsync(request, cancellationToken).ConfigureAwait(false));
		}
		catch (ProjectionIntegrityException ex)
		{
			// The message names the upload or activity id only; the inner cause (file content, driver text) is deliberately not returned.
			return Problem(type: IntegrityProblemType, title: "Reprocess failed.", detail: ex.Message, statusCode: StatusCodes.Status500InternalServerError);
		}
	}

	private static Dictionary<string, string[]> Validate(ReprocessRequest request)
	{
		var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

		// Binding refuses a number and an unknown name, so this guards a scope constructed in code outside the enum.
		if (request.Scope is { } scope && !Enum.IsDefined(scope))
		{
			errors["scope"] = ["Must be daily, body or activities."];
		}

		if (request.From is { } from && request.To is { } to && from > to)
		{
			errors["from"] = ["Must not be after to."];
		}

		CheckSupported(request.From, "from", errors);
		CheckSupported(request.To, "to", errors);

		return errors;
	}

	private static void CheckSupported(DateOnly? day, string field, Dictionary<string, string[]> errors)
	{
		if (day is { Year: < FirstYear or > LastYear })
		{
			errors[field] = [$"Must be a year between {FirstYear} and {LastYear}."];
		}
	}
}
