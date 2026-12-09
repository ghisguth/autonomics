using System.Net;
using System.Text.Json.Nodes;

using Microsoft.AspNetCore.Mvc.Testing;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

public sealed class ApiComponentTests
{
	[Theory]
	[InlineData("/autonomics/api/status")]
	[InlineData("/api/status")]
	public async Task StatusShouldDescribeTheAppAndBothDatabasesAsync(string path)
	{
		// Arrange
		await using var factory = new AutonomicsWebApplicationFactory();
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = await response.Content.ReadFromJsonAsync<JsonObject>(TestContext.Current.CancellationToken);
		json.ShouldNotBeNull();
		json["application"]!.GetValue<string>().ShouldBe("Autonomics");
		json["environment"]!.GetValue<string>().ShouldBe("Production");
		json["database"]!.GetValue<string>().ShouldBe("reachable");
		json["blobDatabase"]!.GetValue<string>().ShouldBe("reachable");
	}

	[Fact]
	public async Task OpenApiDocumentShouldListTheStatusRouteAsync()
	{
		// Arrange
		await using var factory = new AutonomicsWebApplicationFactory();
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri("/autonomics/openapi/v1.json", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
		body.ShouldContain("/api/status");
		body.ShouldContain("/api/internal/sync/garmin");
	}

	[Theory]
	[InlineData("/autonomics/swagger/v1")]
	[InlineData("/swagger/v1")]
	public async Task ScalarShouldBeServedUnderBothPathsAsync(string path)
	{
		// Arrange
		await using var factory = new AutonomicsWebApplicationFactory();
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		response.Content.Headers.ContentType?.MediaType.ShouldBe("text/html");
	}

	[Fact]
	public async Task InternalSyncWithoutTheTokenShouldBeUnauthorizedAsync()
	{
		// Arrange
		await using var factory = new AutonomicsWebApplicationFactory();
		using var client = CreateClient(factory);

		// Act
		using var response = await client.PostAsync(new Uri("/autonomics/api/internal/sync/garmin", UriKind.Relative), content: null, TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
	}

	[Fact]
	public async Task InternalSyncWithTheTokenShouldRecordAStubRunAsync()
	{
		// Arrange
		await using var factory = new AutonomicsWebApplicationFactory();
		using var client = CreateClient(factory);
		using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/autonomics/api/internal/sync/garmin", UriKind.Relative));
		request.Headers.Add("X-Autonomics-Token", AutonomicsWebApplicationFactory.ApiToken);

		// Act
		using var accepted = await client.SendAsync(request, TestContext.Current.CancellationToken);
		using var runs = await client.GetAsync(new Uri("/autonomics/api/sync/runs", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		accepted.StatusCode.ShouldBe(HttpStatusCode.Accepted);
		runs.StatusCode.ShouldBe(HttpStatusCode.OK);
		var list = await runs.Content.ReadFromJsonAsync<JsonArray>(TestContext.Current.CancellationToken);
		list.ShouldNotBeNull();
		list.Count.ShouldBe(1);
		list[0]!["status"]!.GetValue<string>().ShouldBe("stub");
		list[0]!["trigger"]!.GetValue<string>().ShouldBe("schedule");
	}

	[Theory]
	[InlineData("/autonomics/api/nope")]
	[InlineData("/api/nope")]
	[InlineData("/autonomics/api/internal/nope")]
	public async Task UnknownApiRouteShouldReturnNotFoundProblemDetailsAsync(string path)
	{
		// Arrange
		await using var factory = new AutonomicsWebApplicationFactory();
		using var client = CreateClient(factory);
		using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.Relative));
		request.Headers.Add("X-Autonomics-Token", AutonomicsWebApplicationFactory.ApiToken);

		// Act
		using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
		response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
		var json = await response.Content.ReadFromJsonAsync<JsonObject>(TestContext.Current.CancellationToken);
		json.ShouldNotBeNull();
		json["status"]!.GetValue<int>().ShouldBe(404);
	}

	[Fact]
	public async Task UnknownInternalApiRouteWithoutTheTokenShouldBeUnauthorizedAsync()
	{
		// Arrange
		await using var factory = new AutonomicsWebApplicationFactory();
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri("/autonomics/api/internal/nope", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
	}

	[Theory]
	[InlineData("/autonomics/")]
	[InlineData("/autonomics/some/client/route")]
	public async Task ClientRoutesShouldServeTheSpaIndexAsync(string path)
	{
		// Arrange
		await using var factory = new AutonomicsWebApplicationFactory();
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		response.Content.Headers.ContentType?.MediaType.ShouldBe("text/html");
		var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
		body.ShouldContain(AutonomicsWebApplicationFactory.IndexMarker);
	}

	private static HttpClient CreateClient(AutonomicsWebApplicationFactory factory) =>
		factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
}
