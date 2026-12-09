using Autonomics.Middlewares;
using Autonomics.Options;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Shouldly;

using Xunit;

using MsOptions = Microsoft.Extensions.Options.Options;

namespace Autonomics.Tests.Middlewares;

public sealed class ApiTokenMiddlewareTests
{
	private const string InternalPath = "/api/internal/sync/garmin";

	[Fact]
	public async Task InternalRouteWithTheRightTokenShouldPassAsync()
	{
		// Arrange
		var (middleware, called) = Create("secret", Environments.Production);
		var context = Request(InternalPath, "secret");

		// Act
		await middleware.InvokeAsync(context);

		// Assert
		called().ShouldBeTrue();
	}

	[Theory]
	[InlineData(null)]
	[InlineData("wrong")]
	public async Task InternalRouteWithoutTheRightTokenShouldBeUnauthorizedAsync(string? header)
	{
		// Arrange
		var (middleware, called) = Create("secret", Environments.Production);
		var context = Request(InternalPath, header);

		// Act
		await middleware.InvokeAsync(context);

		// Assert
		called().ShouldBeFalse();
		context.Response.StatusCode.ShouldBe(StatusCodes.Status401Unauthorized);
	}

	[Fact]
	public async Task UnsetTokenShouldRejectInternalRoutesInProductionAsync()
	{
		// Arrange
		var (middleware, called) = Create(token: null, Environments.Production);
		var context = Request(InternalPath, header: null);

		// Act
		await middleware.InvokeAsync(context);

		// Assert
		called().ShouldBeFalse();
		context.Response.StatusCode.ShouldBe(StatusCodes.Status401Unauthorized);
	}

	[Fact]
	public async Task UnsetTokenShouldAllowInternalRoutesInDevelopmentAsync()
	{
		// Arrange
		var (middleware, called) = Create(token: null, Environments.Development);
		var context = Request(InternalPath, header: null);

		// Act
		await middleware.InvokeAsync(context);

		// Assert
		called().ShouldBeTrue();
	}

	[Fact]
	public async Task SpaRoutesShouldNeverNeedTheTokenAsync()
	{
		// Arrange
		var (middleware, called) = Create("secret", Environments.Production);
		var context = Request("/api/sync/runs", header: null);

		// Act
		await middleware.InvokeAsync(context);

		// Assert
		called().ShouldBeTrue();
	}

	private static (ApiTokenMiddleware Middleware, Func<bool> Called) Create(string? token, string environmentName)
	{
		var called = false;
		var environment = Substitute.For<IHostEnvironment>();
		environment.EnvironmentName.Returns(environmentName);
		var middleware = new ApiTokenMiddleware(
			_ =>
			{
				called = true;
				return Task.CompletedTask;
			},
			MsOptions.Create(new ApiTokenOptions { Token = token }),
			environment,
			NullLogger<ApiTokenMiddleware>.Instance);
		return (middleware, () => called);
	}

	private static DefaultHttpContext Request(string path, string? header)
	{
		var context = new DefaultHttpContext();
		context.Request.Method = HttpMethods.Post;
		context.Request.Path = path;
		if (header is not null)
		{
			context.Request.Headers[ApiTokenMiddleware.HeaderName] = header;
		}

		return context;
	}
}
