using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Autonomics.Middlewares;

/// <summary>
/// Maps a database failure at runtime to the <c>503</c> problem every route documents, instead of the unhandled
/// <c>500</c> the exception handler answers. Only <see cref="DbException"/> (and <c>NpgsqlException</c>, its subclass)
/// count, and only while the request is not cancelled: a cancellation stays a cancellation and a pool
/// <see cref="TimeoutException"/> stays unhandled. The problem carries a fixed title and never the exception message,
/// a driver message or a stack trace.
/// </summary>
internal sealed class DatabaseExceptionHandler : IExceptionHandler
{
	private const string UnavailableTitle = "The database is unavailable.";

	private readonly IProblemDetailsService _problemDetails;

	/// <summary>Initializes a new instance of the <see cref="DatabaseExceptionHandler"/> class.</summary>
	/// <param name="problemDetails">Writes the problem response.</param>
	public DatabaseExceptionHandler(IProblemDetailsService problemDetails)
	{
		ArgumentNullException.ThrowIfNull(problemDetails);
		_problemDetails = problemDetails;
	}

	/// <inheritdoc />
	public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
	{
		if (exception is OperationCanceledException || cancellationToken.IsCancellationRequested || !IsDatabaseFailure(exception))
		{
			return false;
		}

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

	// The driver's own exception types all derive from DbException; the walk covers one that arrives wrapped, and
	// never matches a cancellation or an unrelated failure, which the default handler answers.
	private static bool IsDatabaseFailure(Exception exception)
	{
		var pending = new Stack<Exception>();
		pending.Push(exception);
		while (pending.Count > 0)
		{
			var current = pending.Pop();
			if (current is DbException)
			{
				return true;
			}

			if (current is AggregateException aggregate)
			{
				foreach (var inner in aggregate.InnerExceptions)
				{
					pending.Push(inner);
				}
			}
			else if (current.InnerException is { } next)
			{
				pending.Push(next);
			}
		}

		return false;
	}
}
