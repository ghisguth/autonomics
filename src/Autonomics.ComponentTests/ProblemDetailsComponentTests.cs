using System.Net;
using System.Text.Json.Nodes;

using Autonomics.Storage;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

/// <summary>An unhandled exception in the app answers a ProblemDetails body that leaks nothing, never an empty 500.</summary>
public sealed class ProblemDetailsComponentTests
{
	private const string Secret = "secret-internal-detail-4711";

	[Fact]
	public async Task AnUnhandledExceptionInProductionShouldReturnAProblemJsonWithoutTheExceptionAsync()
	{
		// Arrange: a context factory that throws behind a real route is the only test hook; production code stays untouched.
		await using var inner = new AutonomicsWebApplicationFactory();
		await using var factory = inner.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
		{
			services.RemoveAll<IDbContextFactory<AutonomicsDbContext>>();
			services.AddSingleton<IDbContextFactory<AutonomicsDbContext>>(new ThrowingContextFactory());
		}));
		using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

		// Act
		using var response = await client.GetAsync(new Uri("/autonomics/api/strength?from=2026-01-01&to=2026-01-31", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
		response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
		response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/problem+json");
		JsonNode.Parse(body)!["status"]!.GetValue<int>().ShouldBe(500);
		body.ShouldNotContain(Secret);
		body.ShouldNotContain(nameof(ThrowingContextFactory));
		body.ShouldNotContain(" at ");
	}

	private sealed class ThrowingContextFactory : IDbContextFactory<AutonomicsDbContext>
	{
		public AutonomicsDbContext CreateDbContext() => throw new InvalidOperationException(Secret);
	}
}
