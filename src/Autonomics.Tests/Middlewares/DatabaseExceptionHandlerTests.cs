using System.Net.Sockets;

using Autonomics.Middlewares;
using Autonomics.Tests.GarminAuth;

using Microsoft.AspNetCore.Http;

using Npgsql;

using NSubstitute;

using Shouldly;

using Xunit;

namespace Autonomics.Tests.Middlewares;

public sealed class DatabaseExceptionHandlerTests
{
	[Theory]
	[InlineData("42P01")]
	[InlineData("42703")]
	[InlineData("23505")]
	public async Task SchemaOrProgrammingErrorShouldPassThroughAsync(string sqlState)
	{
		// Arrange
		var (handler, problems, logger) = Create();
		var context = new DefaultHttpContext();

		// Act
		var handled = await handler.TryHandleAsync(context, new PostgresException("relation does not exist", "ERROR", "ERROR", sqlState), TestContext.Current.CancellationToken);

		// Assert
		handled.ShouldBeFalse();
		await problems.DidNotReceive().WriteAsync(Arg.Any<ProblemDetailsContext>());
		logger.Lines.ShouldBeEmpty();
	}

	[Theory]
	[InlineData("08006")]
	[InlineData("53300")]
	[InlineData("57P01")]
	public async Task TransientSqlStateShouldAnswer503AndLogOnceAsync(string sqlState)
	{
		// Arrange
		var (handler, problems, logger) = Create();
		var context = new DefaultHttpContext();

		// Act
		var handled = await handler.TryHandleAsync(context, new PostgresException("the database is not reachable", "FATAL", "ERROR", sqlState), TestContext.Current.CancellationToken);

		// Assert
		handled.ShouldBeTrue();
		context.Response.StatusCode.ShouldBe(StatusCodes.Status503ServiceUnavailable);
		logger.Lines.Count(line => line.StartsWith("Warning:", StringComparison.Ordinal)).ShouldBe(1);
		await problems.Received(1).WriteAsync(Arg.Any<ProblemDetailsContext>());
	}

	[Fact]
	public async Task ConnectionFailureShouldAnswer503AndLogOnceAsync()
	{
		// Arrange
		var (handler, problems, logger) = Create();
		var context = new DefaultHttpContext();

		// Act
		var handled = await handler.TryHandleAsync(context, new NpgsqlException("connection refused", new SocketException((int)SocketError.ConnectionRefused)), TestContext.Current.CancellationToken);

		// Assert
		handled.ShouldBeTrue();
		context.Response.StatusCode.ShouldBe(StatusCodes.Status503ServiceUnavailable);
		logger.Lines.Count(line => line.StartsWith("Warning:", StringComparison.Ordinal)).ShouldBe(1);
		await problems.Received(1).WriteAsync(Arg.Any<ProblemDetailsContext>());
	}

	[Fact]
	public async Task WrappedTransientFailureShouldAnswer503Async()
	{
		// Arrange
		var (handler, _, logger) = Create();
		var context = new DefaultHttpContext();
		var failure = new InvalidOperationException("the pool gave up", new NpgsqlException("connection refused", new SocketException((int)SocketError.ConnectionRefused)));

		// Act
		var handled = await handler.TryHandleAsync(context, failure, TestContext.Current.CancellationToken);

		// Assert
		handled.ShouldBeTrue();
		context.Response.StatusCode.ShouldBe(StatusCodes.Status503ServiceUnavailable);
		logger.Lines.Count(line => line.StartsWith("Warning:", StringComparison.Ordinal)).ShouldBe(1);
	}

	[Fact]
	public async Task CancelledRequestShouldPassThroughAsync()
	{
		// Arrange
		var (handler, problems, logger) = Create();
		var context = new DefaultHttpContext();
		using var cts = new CancellationTokenSource();
		await cts.CancelAsync();

		// Act
		var handled = await handler.TryHandleAsync(context, new NpgsqlException("connection refused", new SocketException((int)SocketError.ConnectionRefused)), cts.Token);

		// Assert
		handled.ShouldBeFalse();
		await problems.DidNotReceive().WriteAsync(Arg.Any<ProblemDetailsContext>());
		logger.Lines.ShouldBeEmpty();
	}

	private static (DatabaseExceptionHandler Handler, IProblemDetailsService Problems, ListLogger<DatabaseExceptionHandler> Logger) Create()
	{
		var problems = Substitute.For<IProblemDetailsService>();
		var logger = new ListLogger<DatabaseExceptionHandler>();
		return (new DatabaseExceptionHandler(problems, logger), problems, logger);
	}
}
