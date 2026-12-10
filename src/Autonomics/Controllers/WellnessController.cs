using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Analytics;
using Autonomics.Models;
using Autonomics.Storage;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Autonomics.Controllers;

/// <summary>The projected daily wellness series and the VO2 max trend of a date range (docs/architecture/API.md §6).</summary>
[ApiController]
[Route("api/wellness")]
public sealed class WellnessController : ControllerBase
{
	private readonly IWellnessStore? _store;

	/// <summary>Initializes a new instance of the <see cref="WellnessController"/> class.</summary>
	/// <param name="store">The wellness store, or <see langword="null"/> when no database is configured.</param>
	public WellnessController(IWellnessStore? store = null)
	{
		_store = store;
	}

	/// <summary>Returns the stored days of an inclusive range, the selected metrics of each, and the VO2 max trend over the whole history.</summary>
	/// <param name="from">The first local day, <c>yyyy-MM-dd</c>.</param>
	/// <param name="to">The last local day, <c>yyyy-MM-dd</c>.</param>
	/// <param name="metrics">The metric keys to return, repeated and/or comma separated; absent or empty means all.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The series, <c>400</c> for a missing, bad or reversed range or an unknown metric key, or <c>503</c> without a database.</returns>
	[HttpGet]
	[ProducesResponseType<WellnessResponse>(StatusCodes.Status200OK)]
	[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> GetAsync([FromQuery] string? from, [FromQuery] string? to, [FromQuery] string[]? metrics, CancellationToken cancellationToken)
	{
		if (_store is null)
		{
			return Problem(title: "No database is configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
		}

		var errors = DateRange.TryParse(from, to, out var range);
		var (selected, unknown) = WellnessMetrics.Parse(metrics ?? []);
		if (unknown.Count > 0)
		{
			errors["metrics"] = [$"Unknown metric key {string.Join(", ", unknown.Select(key => $"'{key}'"))}."];
		}

		if (errors.Count > 0)
		{
			return ValidationProblem(new ValidationProblemDetails(errors));
		}

		var keys = new HashSet<string>(selected, StringComparer.Ordinal);
		var days = await _store.GetDaysAsync(range.From, range.To, cancellationToken).ConfigureAwait(false);
		Vo2TrendDto? trend = null;
		if (keys.Contains("vo2Max"))
		{
			var history = await _store.GetVo2HistoryAsync(cancellationToken).ConfigureAwait(false);
			trend = Vo2Trend.Build(history, range.From, range.To);
		}

		return Ok(new WellnessResponse
		{
			From = range.From,
			To = range.To,
			Metrics = selected,
			Days = [.. days.Select(day => WellnessMetrics.Select(day, keys))],
			Vo2Trend = trend,
		});
	}
}
