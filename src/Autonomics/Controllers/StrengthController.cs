using System.Threading;
using System.Threading.Tasks;

using Autonomics.Analytics.Strength;
using Autonomics.Models;
using Autonomics.Storage;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Autonomics.Controllers;

/// <summary>The strength progression of a date range (docs/architecture/API.md §6).</summary>
[ApiController]
[Route("api/strength")]
public sealed class StrengthController : ControllerBase
{
	private readonly IStrengthStore? _store;
	private readonly ISettingsStore? _settings;

	/// <summary>Initializes a new instance of the <see cref="StrengthController"/> class.</summary>
	/// <param name="store">The strength store, or <see langword="null"/> when no database is configured.</param>
	/// <param name="settings">The settings store that holds the weekly template, or <see langword="null"/> when no database is configured.</param>
	public StrengthController(IStrengthStore? store = null, ISettingsStore? settings = null)
	{
		_store = store;
		_settings = settings;
	}

	/// <summary>Groups the strength sessions of an inclusive range by routine, with session tables and an exercise max-weight matrix.</summary>
	/// <param name="from">The first local day, <c>yyyy-MM-dd</c>.</param>
	/// <param name="to">The last local day, <c>yyyy-MM-dd</c>.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The progression, <c>400</c> for a missing, bad, reversed or too long range, or <c>503</c> without a database.</returns>
	[HttpGet]
	[ProducesResponseType<StrengthResponse>(StatusCodes.Status200OK)]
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

		var sessions = await _store.GetSessionsAsync(range.From, range.To, cancellationToken).ConfigureAwait(false);
		var targets = _settings is null ? null : (await _settings.GetAsync(cancellationToken).ConfigureAwait(false)).Targets;
		return Ok(StrengthProgression.Calculate(range.From, range.To, sessions, targets));
	}
}
