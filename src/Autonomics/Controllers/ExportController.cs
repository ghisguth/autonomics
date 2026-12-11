using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.ReadModels;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Autonomics.Controllers;

/// <summary>The range as one Markdown report for an agent chat (docs/architecture/API.md §6). A SPA route: no token.</summary>
[ApiController]
[Route("api/export")]
public sealed class ExportController : ControllerBase
{
	private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

	private readonly LocalCalendar _calendar;
	private readonly ExportService? _service;

	/// <summary>Initializes a new instance of the <see cref="ExportController"/> class.</summary>
	/// <param name="calendar">The calendar whose zone the report prints.</param>
	/// <param name="service">The export service, or <see langword="null"/> when no database is configured.</param>
	public ExportController(LocalCalendar calendar, ExportService? service = null)
	{
		_calendar = calendar;
		_service = service;
	}

	/// <summary>Returns the Markdown report of an inclusive range, as a download.</summary>
	/// <param name="from">The first local day, <c>yyyy-MM-dd</c>.</param>
	/// <param name="to">The last local day, <c>yyyy-MM-dd</c>.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The report as <c>text/markdown</c>, <c>400</c> for a missing, bad, reversed, too long or unsupported range, or <c>503</c> without a database.</returns>
	[HttpGet("markdown")]
	[Produces("text/markdown")]
	[ProducesResponseType(StatusCodes.Status200OK)]
	[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> GetMarkdownAsync([FromQuery] string? from, [FromQuery] string? to, CancellationToken cancellationToken)
	{
		if (_service is null)
		{
			return Problem(title: "No database is configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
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

		var data = await _service.GetAsync(range.From, range.To, cancellationToken).ConfigureAwait(false);
		var text = MarkdownReport.Render(data, AppVersion.Current, _calendar);
		return File(Utf8.GetBytes(text), "text/markdown; charset=utf-8", $"autonomics-{range.From:yyyy-MM-dd}-{range.To:yyyy-MM-dd}.md");
	}
}
