using Autonomics.Middlewares;
using Autonomics.Options;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

using Shouldly;

using Xunit;

using MsOptions = Microsoft.Extensions.Options.Options;

namespace Autonomics.Tests.Middlewares;

public sealed class SameOriginMiddlewareTests
{
	[Fact]
	public async Task GetWithAForeignOriginShouldPassAsync()
	{
		// Arrange
		var (middleware, called, _) = Create();
		var context = Request("GET", "/api/status", "localhost", "https://evil.example");

		// Act
		await middleware.InvokeAsync(context);

		// Assert
		called().ShouldBeTrue();
	}

	[Theory]
	[InlineData("null")]
	[InlineData("not a url")]
	[InlineData("https://evil.example")]
	[InlineData("https://localhost:5273")]
	public async Task PostWithAnOriginThatIsNotTheHostShouldBeForbiddenAsync(string origin)
	{
		// Arrange
		var (middleware, called, problems) = Create();
		var context = Request("POST", "/api/settings/hr-zones", "localhost", origin);

		// Act
		await middleware.InvokeAsync(context);

		// Assert
		called().ShouldBeFalse();
		context.Response.StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
		problems().Single().ProblemDetails.Type.ShouldBe(SameOriginMiddleware.CrossOriginProblemType);
	}

	[Theory]
	[InlineData("https://localhost", "localhost")]
	[InlineData("https://LOCALHOST", "localhost")]
	[InlineData("https://localhost:5201", "localhost:5201")]
	public async Task PostWithTheHostsOwnOriginShouldPassAsync(string origin, string host)
	{
		// Arrange
		var (middleware, called, _) = Create();
		var context = Request("POST", "/api/settings/hr-zones", host, origin);

		// Act
		await middleware.InvokeAsync(context);

		// Assert
		called().ShouldBeTrue();
	}

	[Fact]
	public async Task PostWithoutAnOriginShouldPassAsync()
	{
		// Arrange
		var (middleware, called, _) = Create();
		var context = Request("POST", "/api/settings/hr-zones", "localhost", origin: null);

		// Act
		await middleware.InvokeAsync(context);

		// Assert
		called().ShouldBeTrue();
	}

	[Fact]
	public async Task PostWithADifferentPortShouldBeForbiddenAsync()
	{
		// Arrange
		var (middleware, called, _) = Create();
		var context = Request("POST", "/api/settings/hr-zones", "localhost", "https://localhost:5273");

		// Act
		await middleware.InvokeAsync(context);

		// Assert
		called().ShouldBeFalse();
		context.Response.StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
	}

	[Fact]
	public async Task PostWithAnAllowListedOriginShouldPassAsync()
	{
		// Arrange
		var (middleware, called, _) = Create("https://localhost:5273");
		var context = Request("POST", "/api/settings/hr-zones", "localhost:5201", "https://localhost:5273");

		// Act
		await middleware.InvokeAsync(context);

		// Assert
		called().ShouldBeTrue();
	}

	[Fact]
	public async Task InternalRoutesShouldIgnoreTheOriginAsync()
	{
		// Arrange
		var (middleware, called, _) = Create();
		var context = Request("POST", "/api/internal/sync/garmin", "localhost", "https://evil.example");

		// Act
		await middleware.InvokeAsync(context);

		// Assert
		called().ShouldBeTrue();
	}

	[Fact]
	public async Task PostOutsideTheApiShouldPassAsync()
	{
		// Arrange
		var (middleware, called, _) = Create();
		var context = Request("POST", "/something", "localhost", "https://evil.example");

		// Act
		await middleware.InvokeAsync(context);

		// Assert
		called().ShouldBeTrue();
	}

	[Theory]
	[InlineData("/api/sync/garmin", null)]
	[InlineData("/api/sync/garmin", "text/plain")]
	[InlineData("/api/reprocess", null)]
	[InlineData("/api/reprocess", "text/plain")]
	[InlineData("/api/reprocess", "not a media type")]
	public async Task SyncAndReprocessWithoutJsonShouldBeUnsupportedAsync(string path, string? contentType)
	{
		// Arrange
		var (middleware, called, _) = Create();
		var context = Request("POST", path, "localhost", origin: null);
		context.Request.ContentType = contentType;

		// Act
		await middleware.InvokeAsync(context);

		// Assert
		called().ShouldBeFalse();
		context.Response.StatusCode.ShouldBe(StatusCodes.Status415UnsupportedMediaType);
	}

	[Theory]
	[InlineData("application/json")]
	[InlineData("application/json; charset=utf-8")]
	[InlineData("Application/JSON")]
	public async Task SyncWithJsonShouldPassAsync(string contentType)
	{
		// Arrange
		var (middleware, called, _) = Create();
		var context = Request("POST", "/api/sync/garmin", "localhost", "https://localhost");
		context.Request.ContentType = contentType;

		// Act
		await middleware.InvokeAsync(context);

		// Assert
		called().ShouldBeTrue();
	}

	[Fact]
	public async Task OtherRoutesShouldNotNeedJsonAsync()
	{
		// Arrange
		var (middleware, called, _) = Create();
		var context = Request("POST", "/api/fitindex/uploads", "localhost", origin: null);

		// Act
		await middleware.InvokeAsync(context);

		// Assert
		called().ShouldBeTrue();
	}

	[Fact]
	public async Task ForeignOriginShouldBeRefusedBeforeTheContentTypeAsync()
	{
		// Arrange
		var (middleware, called, problems) = Create();
		var context = Request("POST", "/api/reprocess", "localhost", "https://evil.example");
		context.Request.ContentType = "text/plain";

		// Act
		await middleware.InvokeAsync(context);

		// Assert
		called().ShouldBeFalse();
		context.Response.StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
		problems().Single().ProblemDetails.Type.ShouldBe(SameOriginMiddleware.CrossOriginProblemType);
	}

	private static (SameOriginMiddleware Middleware, Func<bool> Called, Func<List<ProblemDetailsContext>> Problems) Create(params string[] allowedOrigins)
	{
		var called = false;
		var written = new List<ProblemDetailsContext>();
		var service = new RecordingProblemDetailsService(written);
		var middleware = new SameOriginMiddleware(
			_ =>
			{
				called = true;
				return Task.CompletedTask;
			},
			MsOptions.Create(new SameOriginOptions { AllowedOrigins = allowedOrigins }),
			service,
			NullLogger<SameOriginMiddleware>.Instance);
		return (middleware, () => called, () => written);
	}

	private static DefaultHttpContext Request(string method, string path, string host, string? origin)
	{
		var context = new DefaultHttpContext();
		context.Request.Method = method;
		context.Request.Path = path;
		context.Request.Host = new HostString(host);
		context.Request.ContentType = "application/json";
		if (origin is not null)
		{
			context.Request.Headers.Origin = origin;
		}

		return context;
	}

	private sealed class RecordingProblemDetailsService(List<ProblemDetailsContext> written) : IProblemDetailsService
	{
		public ValueTask WriteAsync(ProblemDetailsContext context)
		{
			written.Add(context);
			return ValueTask.CompletedTask;
		}
	}
}
