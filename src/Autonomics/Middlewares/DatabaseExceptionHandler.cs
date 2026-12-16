using System;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

using Npgsql;

namespace Autonomics.Middlewares;

/// <summary>
/// Maps a transient database failure at runtime — Npgsql's <see cref="NpgsqlException.IsTransient"/> (a connection
/// failure or a timeout) or a SQLSTATE class 08, 53 or 57P — to the <c>503</c> problem every route documents, and
/// logs a warning, instead of the unhandled <c>500</c> the exception handler answers. Any other database error — a
/// schema or programming error such as 42P01, 42703 or 23505 — passes through to that handler. Only while the request
/// is not cancelled: a cancellation stays a cancellation and a pool <see cref="TimeoutException"/> stays unhandled.
/// The problem carries a fixed title and never the exception message, a driver message or a stack trace.
/// </summary>
internal sealed partial class DatabaseExceptionHandler : IExceptionHandler
{
	private const string UnavailableTitle = "The database is unavailable.";

	private readonly IProblemDetailsService _problemDetails;
	private readonly ILogger<DatabaseExceptionHandler> _logger;

	/// <summary>Initializes a new instance of the <see cref="DatabaseExceptionHandler"/> class.</summary>
	/// <param name="problemDetails">Writes the problem response.</param>
	/// <param name="logger">Logs the warning a transient failure answers.</param>
	public DatabaseExceptionHandler(IProblemDetailsService problemDetails, ILogger<DatabaseExceptionHandler> logger)
	{
		ArgumentNullException.ThrowIfNull(problemDetails);
		ArgumentNullException.ThrowIfNull(logger);
		_problemDetails = problemDetails;
		_logger = logger;
	}

	/// <inheritdoc />
	public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
	{
		if (exception is OperationCanceledException || cancellationToken.IsCancellationRequested)
		{
			return false;
		}

		if (DatabaseErrors.Find(exception, IsTransientDatabaseFailure) is not { } cause)
		{
			return false;
		}

		// The exception middleware logs an exception no handler answers; a handled one is silent unless logged here.
		LogTransientFailure(_logger, cause.GetType().Name);
		httpContext.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
		await _problemDetails.WriteAsync(new ProblemDetailsContext
		{
			HttpContext = httpContext,
			ProblemDetails = new ProblemDetails
			{
				Status = StatusCodes.Status503ServiceUnavailable,
				Title = UnavailableTitle,
			},
		}).ConfigureAwait(false);
		return true;
	}

	[LoggerMessage(Level = LogLevel.Warning, Message = "The database failed transiently ({CauseType}); the request answers 503")]
	private static partial void LogTransientFailure(ILogger logger, string causeType);

	// The driver's own exception types all derive from DbException; the walk covers one that arrives wrapped, and never
	// matches a cancellation or an unrelated failure, which the default handler answers. Transient is Npgsql's own
	// verdict or a SQLSTATE class 08 (connection), 53 (resources) or 57P (operator intervention); a schema or
	// programming error (42P01, 42703, 23505, …) passes through to the normal 500 path.
	private static bool IsTransientDatabaseFailure(Exception exception) => exception switch
	{
		NpgsqlException { IsTransient: true } => true,
		PostgresException { SqlState: { } sqlState } => sqlState.StartsWith("08", StringComparison.Ordinal)
			|| sqlState.StartsWith("53", StringComparison.Ordinal)
			|| sqlState.StartsWith("57P", StringComparison.Ordinal),
		_ => false,
	};
}
