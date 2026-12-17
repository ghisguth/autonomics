using System.Threading;
using System.Threading.Tasks;

using Autonomics.Analytics.Runs;
using Autonomics.Models;
using Autonomics.Storage;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Autonomics.Controllers;

/// <summary>The like-for-like run comparisons of a date range (docs/architecture/API.md §6).</summary>
[ApiController]
[Route("api/runs")]
public sealed class RunsController : ControllerBase
{
	private readonly IRunComparisonStore? _store;
	private readonly ISettingsStore? _settings;

	/// <summary>Initializes a new instance of the <see cref="RunsController"/> class.</summary>
	/// <param name="store">The run store, or <see langword="null"/> when no database is configured.</param>
	/// <param name="settings">The settings store that holds the planned-Z2 ceilings, or <see langword="null"/> when no database is configured.</param>
	public RunsController(IRunComparisonStore? store = null, ISettingsStore? settings = null)
	{
		_store = store;
		_settings = settings;
	}

	/// <summary>Groups the runs of an inclusive range by workout type and compares each group first to latest.</summary>
	/// <param name="from">The first local day, <c>yyyy-MM-dd</c>.</param>
	/// <param name="to">The last local day, <c>yyyy-MM-dd</c>.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The comparisons, <c>400</c> for a missing, bad, reversed or too long range, or <c>503</c> without a database.</returns>
	[HttpGet("comparisons")]
	[ProducesResponseType<RunComparisonsResponse>(StatusCodes.Status200OK)]
	[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> GetComparisonsAsync([FromQuery] string? from, [FromQuery] string? to, CancellationToken cancellationToken)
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

		var runs = await _store.GetRunsAsync(range.From, range.To, cancellationToken).ConfigureAwait(false);

		// Z2 compliance is graded on read, so the ceilings need no reprocess; without a settings store the defaults judge.
		var classification = _settings is null ? null : (await _settings.GetAsync(cancellationToken).ConfigureAwait(false)).RunClassification;
		return Ok(RunComparisons.Calculate(range.From, range.To, runs, classification));
	}
}
