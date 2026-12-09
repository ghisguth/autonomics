using System;
using System.Threading.Tasks;

using Autonomics.Options;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Autonomics.Middlewares;

/// <summary>
/// Guards the internal routes (<c>/api/internal/**</c>, called only by the sync CronJobs) with the
/// <c>X-Autonomics-Token</c> header. SPA routes stay open on the LAN (docs/architecture/API.md §1). With no token
/// configured the middleware lets internal requests through in Development and rejects them everywhere else, so a
/// production deployment that lost its secret fails closed.
/// </summary>
internal sealed partial class ApiTokenMiddleware
{
	/// <summary>The request header that carries the token.</summary>
	public const string HeaderName = "X-Autonomics-Token";

	private static readonly PathString InternalPrefix = new("/api/internal");

	private readonly RequestDelegate _next;
	private readonly IOptions<ApiTokenOptions> _options;
	private readonly IHostEnvironment _environment;
	private readonly ILogger<ApiTokenMiddleware> _logger;

	/// <summary>Initializes a new instance of the <see cref="ApiTokenMiddleware"/> class.</summary>
	/// <param name="next">The next middleware.</param>
	/// <param name="options">The configured token.</param>
	/// <param name="environment">The hosting environment.</param>
	/// <param name="logger">The logger.</param>
	public ApiTokenMiddleware(RequestDelegate next, IOptions<ApiTokenOptions> options, IHostEnvironment environment, ILogger<ApiTokenMiddleware> logger)
	{
		_next = next;
		_options = options;
		_environment = environment;
		_logger = logger;
	}

	/// <summary>Runs the check for one request.</summary>
	/// <param name="httpContext">The request context.</param>
	/// <returns>A task that completes when the request is handled.</returns>
	public Task InvokeAsync(HttpContext httpContext)
	{
		ArgumentNullException.ThrowIfNull(httpContext);

		if (!httpContext.Request.Path.StartsWithSegments(InternalPrefix, StringComparison.OrdinalIgnoreCase))
		{
			return _next(httpContext);
		}

		var configuredToken = _options.Value.Token;
		if (string.IsNullOrEmpty(configuredToken))
		{
			if (_environment.IsDevelopment())
			{
				return _next(httpContext);
			}

			LogTokenNotConfigured(_logger, httpContext.Request.Path);
			httpContext.Response.StatusCode = StatusCodes.Status401Unauthorized;
			return Task.CompletedTask;
		}

		if (!httpContext.Request.Headers.TryGetValue(HeaderName, out var headerValue)
			|| !string.Equals(headerValue.ToString(), configuredToken, StringComparison.Ordinal))
		{
			httpContext.Response.StatusCode = StatusCodes.Status401Unauthorized;
			return Task.CompletedTask;
		}

		return _next(httpContext);
	}

	[LoggerMessage(Level = LogLevel.Warning, Message = "Rejected {Path}: no API token is configured outside Development")]
	private static partial void LogTokenNotConfigured(ILogger logger, PathString path);
}
