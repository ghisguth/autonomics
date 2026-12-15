using System.Net;
using System.Text;
using System.Text.Json.Nodes;

using Microsoft.AspNetCore.Mvc.Testing;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

/// <summary>A database that throws at runtime answers the 503 problem every route documents, never an unhandled 500.</summary>
public sealed class DbOutageComponentTests
{
	[Theory]
	[InlineData("api/throttle?from=2026-12-07&to=2026-12-09")]
	[InlineData("api/throttle/history?from=2026-12-07&to=2026-12-09")]
	[InlineData("api/summary?from=2026-12-07&to=2026-12-09")]
	[InlineData("api/weekly?from=2026-12-07&to=2026-12-09")]
	[InlineData("api/runs/comparisons?from=2026-12-07&to=2026-12-09")]
	[InlineData("api/strength?from=2026-12-07&to=2026-12-09")]
	[InlineData("api/activities?from=2026-12-07&to=2026-12-09")]
	[InlineData("api/activities/90000000011")]
	[InlineData("api/wellness?from=2026-12-07&to=2026-12-09")]
	[InlineData("api/body?from=2026-12-07&to=2026-12-09")]
	[InlineData("api/body/goal?date=2026-12-09")]
	[InlineData("api/day-tags?from=2026-12-07&to=2026-12-09")]
	[InlineData("api/hypotheses")]
	[InlineData("api/export/markdown?from=2026-12-07&to=2026-12-09")]
	[InlineData("api/settings")]
	[InlineData("api/settings/hr-zones")]
	[InlineData("api/sync/runs")]
	[InlineData("api/auth/garmin/status")]
	public async Task EveryDatabaseRouteWithADatabaseThatThrowsShouldAnswer503Async(string path)
	{
		// Arrange
		await using var factory = AutonomicsWebApplicationFactory.WithUnreachableDatabase();
		using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

		// Act
		using var response = await client.GetAsync(new Uri("/autonomics/" + path, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
		response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/problem+json");
		var problem = await response.Content.ReadFromJsonAsync<JsonObject>(TestContext.Current.CancellationToken);
		problem!["status"]!.GetValue<int>().ShouldBe(503);
		problem["title"]!.GetValue<string>().ShouldBe("The database is unavailable.");
		problem.ContainsKey("detail").ShouldBeFalse();
		problem["type"]!.GetValue<string>().StartsWith("urn:autonomics:", StringComparison.Ordinal).ShouldBeFalse();
	}

	[Fact]
	public async Task ReprocessWithADatabaseThatThrowsShouldAnswer503Async()
	{
		// Arrange
		await using var factory = AutonomicsWebApplicationFactory.WithUnreachableDatabase();
		using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

		// Act
		using var content = new StringContent("{}", Encoding.UTF8, "application/json");
		using var response = await client.PostAsync(new Uri("/autonomics/api/reprocess", UriKind.Relative), content, TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
		response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/problem+json");
	}

	[Fact]
	public async Task StatusShouldAnswerOkAndReportTheDatabasesUnreachableAsync()
	{
		// passes-at-base: GET /api/status keeps answering 200 with the databases unreachable when the database throws at runtime
		// Arrange
		await using var factory = AutonomicsWebApplicationFactory.WithUnreachableDatabase();
		using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

		// Act
		using var response = await client.GetAsync(new Uri("/autonomics/api/status", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var body = await response.Content.ReadFromJsonAsync<JsonObject>(TestContext.Current.CancellationToken);
		body!["database"]!.GetValue<string>().ShouldBe("unreachable");
		body["blobDatabase"]!.GetValue<string>().ShouldBe("unreachable");
	}
}
