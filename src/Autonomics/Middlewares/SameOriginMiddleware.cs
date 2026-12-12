using System;
using System.Linq;
using System.Threading.Tasks;

using Autonomics.Options;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace Autonomics.Middlewares;

/// <summary>
/// Keeps a page on another origin from writing through the LAN-open SPA routes: an unsafe request (not GET, HEAD, OPTIONS
/// or TRACE) to <c>/api/**</c> outside <c>/api/internal/**</c> whose <c>Origin</c> names a different host answers 403, and
/// "Sync now" and reprocess additionally need <c>Content-Type: application/json</c> (415), so no preflight-free simple
/// request reaches them. A request without <c>Origin</c> (CronJobs, curl, tests) passes the Origin rule.
/// </summary>
internal sealed partial class SameOriginMiddleware
{
	/// <summary>The problem type of a refused cross-origin write.</summary>
	public const string CrossOriginProblemType = "urn:autonomics:problem:cross-origin";

	private static readonly PathString ApiPrefix = new("/api");
	private static readonly PathString InternalPrefix = new("/api/internal");
	private static readonly PathString[] JsonOnlyPaths = [new("/api/sync/garmin"), new("/api/reprocess")];

	private readonly RequestDelegate _next;
	private readonly IOptions<SameOriginOptions> _options;
	private readonly IProblemDetailsService _problems;
	private readonly ILogger<SameOriginMiddleware> _logger;

	/// <summary>Initializes a new instance of the <see cref="SameOriginMiddleware"/> class.</summary>
	/// <param name="next">The next middleware.</param>
	/// <param name="options">The allowed foreign origins.</param>
	/// <param name="problems">Writes the problem documents.</param>
	/// <param name="logger">The logger.</param>
	public SameOriginMiddleware(RequestDelegate next, IOptions<SameOriginOptions> options, IProblemDetailsService problems, ILogger<SameOriginMiddleware> logger)
	{
		_next = next;
		_options = options;
		_problems = problems;
		_logger = logger;
	}

	/// <summary>Runs the checks for one request.</summary>
	/// <param name="httpContext">The request context.</param>
	/// <returns>A task that completes when the request is handled.</returns>
	public async Task InvokeAsync(HttpContext httpContext)
	{
		ArgumentNullException.ThrowIfNull(httpContext);

		var request = httpContext.Request;
		if (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) || HttpMethods.IsOptions(request.Method) || HttpMethods.IsTrace(request.Method)
			|| !request.Path.StartsWithSegments(ApiPrefix, StringComparison.OrdinalIgnoreCase)
			|| request.Path.StartsWithSegments(InternalPrefix, StringComparison.OrdinalIgnoreCase))
		{
			await _next(httpContext).ConfigureAwait(false);
			return;
		}

		if (request.Headers.TryGetValue(HeaderNames.Origin, out var origin) && !IsAllowed(origin.ToString(), request.Host.Value))
		{
			LogCrossOrigin(_logger, request.Path);
			await WriteProblemAsync(httpContext, StatusCodes.Status403Forbidden, CrossOriginProblemType, "Cross-origin writes are not allowed.").ConfigureAwait(false);
			return;
		}

		if (JsonOnlyPaths.Any(p => request.Path.StartsWithSegments(p, StringComparison.OrdinalIgnoreCase)) && !IsJson(request.ContentType))
		{
			await WriteProblemAsync(httpContext, StatusCodes.Status415UnsupportedMediaType, type: null, "This route needs Content-Type: application/json.").ConfigureAwait(false);
			return;
		}

		await _next(httpContext).ConfigureAwait(false);
	}

	private static bool IsJson(string? contentType) =>
		MediaTypeHeaderValue.TryParse(contentType, out var parsed) && parsed.MediaType.Equals("application/json", StringComparison.OrdinalIgnoreCase);

	[LoggerMessage(Level = LogLevel.Warning, Message = "Refused cross-origin write to {Path}")]
	private static partial void LogCrossOrigin(ILogger logger, PathString path);

	private bool IsAllowed(string origin, string? host)
	{
		if (_options.Value.AllowedOrigins.Contains(origin, StringComparer.OrdinalIgnoreCase))
		{
			return true;
		}

		return Uri.TryCreate(origin, UriKind.Absolute, out var uri) && string.Equals(uri.Authority, host, StringComparison.OrdinalIgnoreCase);
	}

	private async Task WriteProblemAsync(HttpContext httpContext, int status, string? type, string title)
	{
		httpContext.Response.StatusCode = status;
		await _problems.WriteAsync(new ProblemDetailsContext
		{
			HttpContext = httpContext,
			ProblemDetails = new ProblemDetails { Status = status, Type = type, Title = title },
		}).ConfigureAwait(false);
	}
}
