using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

/// <summary>
/// One inventory of every route the app maps, with the guard that fails when a route is mapped without being listed here,
/// and the checks that hold for every entry: the no-database answer, the OpenAPI document and the probes.
/// </summary>
public sealed class EndpointInventoryComponentTests
{
	private const string SettingsBody = """{"throttle":{"minimumSignals":3},"runClassification":{"rules":[]},"targets":{"weightMinKg":70,"weightMaxKg":80,"leanMassFloorKg":55}}""";
	private const string ZoneBody = """{"validFrom":"2017-01-01","method":"percentMax","maxHrBpm":190,"restingHrBpm":50}""";
	private const string Range = "?from=2026-12-07&to=2026-12-09";

	/// <summary>Every route the app maps: <c>"&lt;METHOD&gt; &lt;pattern&gt;"</c> as ASP.NET Core reports it. The inventory is the list M3.3 and M3.4 build on.</summary>
	private static readonly Entry[] Inventory =
	[
		new("GET", "api/status", NeedsDatabase: false, Controller: true),
		new("POST", "api/internal/sync/garmin", NeedsDatabase: true, Controller: true),
		new("POST", "api/sync/garmin", NeedsDatabase: true, Controller: true),
		new("POST", "api/sync/garmin/backfill", NeedsDatabase: true, Controller: true),
		new("GET", "api/sync/runs", NeedsDatabase: true, Controller: true),
		new("GET", "api/auth/garmin/status", NeedsDatabase: true, Controller: true),
		new("POST", "api/auth/garmin/login", NeedsDatabase: true, Controller: true),
		new("POST", "api/auth/garmin/mfa", NeedsDatabase: true, Controller: true),
		new("POST", "api/fitindex/uploads", NeedsDatabase: true, Controller: true),
		new("POST", "api/reprocess", NeedsDatabase: true, Controller: true),
		new("GET", "api/throttle", NeedsDatabase: true, Controller: true),
		new("GET", "api/throttle/history", NeedsDatabase: true, Controller: true),
		new("GET", "api/summary", NeedsDatabase: true, Controller: true),
		new("GET", "api/weekly", NeedsDatabase: true, Controller: true),
		new("GET", "api/runs/comparisons", NeedsDatabase: true, Controller: true),
		new("GET", "api/strength", NeedsDatabase: true, Controller: true),
		new("GET", "api/activities", NeedsDatabase: true, Controller: true),
		new("GET", "api/activities/{activityId:long}", NeedsDatabase: true, Controller: true),
		new("PUT", "api/activities/{activityId:long}/workout-type", NeedsDatabase: true, Controller: true),
		new("GET", "api/wellness", NeedsDatabase: true, Controller: true),
		new("GET", "api/body", NeedsDatabase: true, Controller: true),
		new("GET", "api/body/goal", NeedsDatabase: true, Controller: true),
		new("GET", "api/body/last", NeedsDatabase: true, Controller: true),
		new("GET", "api/day-tags", NeedsDatabase: true, Controller: true),
		new("PUT", "api/day-tags/{date}", NeedsDatabase: true, Controller: true),
		new("GET", "api/hypotheses", NeedsDatabase: true, Controller: true),
		new("GET", "api/export/markdown", NeedsDatabase: true, Controller: true),
		new("GET", "api/settings", NeedsDatabase: true, Controller: true),
		new("PUT", "api/settings", NeedsDatabase: true, Controller: true),
		new("GET", "api/settings/hr-zones", NeedsDatabase: true, Controller: true),
		new("POST", "api/settings/hr-zones", NeedsDatabase: true, Controller: true),
		new("PUT", "api/settings/hr-zones/{validFrom}", NeedsDatabase: true, Controller: true),
		new("DELETE", "api/settings/hr-zones/{validFrom}", NeedsDatabase: true, Controller: true),
		new("*", "healthz", NeedsDatabase: false, Controller: false),
		new("*", "livez", NeedsDatabase: false, Controller: false),
		new("*", "readyz", NeedsDatabase: false, Controller: false),
		new("*", "health", NeedsDatabase: false, Controller: false),
		new("GET", "openapi/{documentName}.json", NeedsDatabase: false, Controller: false),
		new("GET", "autonomics/swagger", NeedsDatabase: false, Controller: false),
		new("GET", "swagger", NeedsDatabase: false, Controller: false),
		new("GET", "swagger/{documentName?}", NeedsDatabase: false, Controller: false),
		new("GET", "swagger/scalar.js", NeedsDatabase: false, Controller: false),
		new("GET", "swagger/scalar.aspnetcore.js", NeedsDatabase: false, Controller: false),
		new("GET", "swagger/favicon.svg", NeedsDatabase: false, Controller: false),
		new("GET", "autonomics/swagger/{documentName?}", NeedsDatabase: false, Controller: false),
		new("GET", "autonomics/swagger/scalar.js", NeedsDatabase: false, Controller: false),
		new("GET", "autonomics/swagger/scalar.aspnetcore.js", NeedsDatabase: false, Controller: false),
		new("GET", "autonomics/swagger/favicon.svg", NeedsDatabase: false, Controller: false),
		new("*", "api/{**slug}", NeedsDatabase: false, Controller: false),
		new("GET", "{*path:nonfile}", NeedsDatabase: false, Controller: false),
		new("HEAD", "{*path:nonfile}", NeedsDatabase: false, Controller: false),
	];

	public static TheoryData<string, string, bool> DatabaseRoutes
	{
		get
		{
			var data = new TheoryData<string, string, bool>();
			foreach (var entry in Inventory.Where(e => e.NeedsDatabase))
			{
				data.Add(entry.Method, entry.Pattern, true);
				data.Add(entry.Method, entry.Pattern, false);
			}

			return data;
		}
	}

	public static TheoryData<string, string> UnsafeSpaRoutes
	{
		get
		{
			var data = new TheoryData<string, string>();
			foreach (var entry in Inventory.Where(e => e.Method is not ("GET" or "*" or "HEAD") && !e.Pattern.StartsWith("api/internal/", StringComparison.Ordinal)))
			{
				data.Add(entry.Method, entry.Pattern);
			}

			return data;
		}
	}

	[Theory]
	[MemberData(nameof(UnsafeSpaRoutes))]
	public async Task EveryUnsafeSpaRouteWithAForeignOriginShouldAnswer403Async(string method, string pattern)
	{
		// Arrange
		ArgumentNullException.ThrowIfNull(pattern);
		await using var factory = new AutonomicsWebApplicationFactory();
		using var client = CreateClient(factory);
		using var request = Build(method, pattern, withPathBase: true);
		request.Headers.Add("Origin", "https://evil.example");

		// Act
		using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
		var problem = await response.Content.ReadFromJsonAsync<JsonObject>(TestContext.Current.CancellationToken);
		problem!["type"]!.GetValue<string>().ShouldBe("urn:autonomics:problem:cross-origin");
		(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldNotContain("evil.example");
	}

	[Theory]
	[MemberData(nameof(UnsafeSpaRoutes))]
	public async Task EveryUnsafeSpaRouteWithTheOwnOriginShouldNotAnswer403Async(string method, string pattern)
	{
		// passes-at-base: guards that same-origin SPA writes keep working; the red test is EveryUnsafeSpaRouteWithAForeignOriginShouldAnswer403Async
		// Arrange
		ArgumentNullException.ThrowIfNull(pattern);
		await using var factory = AutonomicsWebApplicationFactory.WithoutDatabase();
		using var client = CreateClient(factory);
		using var request = Build(method, pattern, withPathBase: true);
		request.Headers.Add("Origin", "https://localhost");

		// Act
		using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
	}

	[Fact]
	public async Task InternalSyncWithAForeignOriginShouldBeAnsweredLikeWithoutOneAsync()
	{
		// passes-at-base: guards that the internal sync route ignores Origin; the red test is EveryUnsafeSpaRouteWithAForeignOriginShouldAnswer403Async
		// Arrange
		await using var factory = AutonomicsWebApplicationFactory.WithoutDatabase();
		using var client = CreateClient(factory);
		using var plain = Build("POST", "api/internal/sync/garmin", withPathBase: true);
		using var foreign = Build("POST", "api/internal/sync/garmin", withPathBase: true);
		foreign.Headers.Add("Origin", "https://evil.example");

		// Act
		using var expected = await client.SendAsync(plain, TestContext.Current.CancellationToken);
		using var response = await client.SendAsync(foreign, TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldNotBe(HttpStatusCode.Forbidden);
		response.StatusCode.ShouldBe(expected.StatusCode);
	}

	[Theory]
	[InlineData("api/sync/garmin", null)]
	[InlineData("api/sync/garmin", "text/plain")]
	[InlineData("api/reprocess", "text/plain")]
	[InlineData("api/sync/garmin/backfill", null)]
	public async Task SyncAndReprocessWithoutJsonShouldAnswer415Async(string pattern, string? contentType)
	{
		// Arrange
		await using var factory = AutonomicsWebApplicationFactory.WithoutDatabase();
		using var client = CreateClient(factory);
		using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/autonomics/" + pattern, UriKind.Relative));
		if (contentType is not null)
		{
			request.Content = new StringContent(string.Empty, Encoding.UTF8, contentType);
		}

		// Act
		using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.UnsupportedMediaType);
	}

	[Fact]
	public async Task ReprocessWithJsonShouldNotAnswer415Async()
	{
		// passes-at-base: guards that JSON reprocess keeps working; the red test is SyncAndReprocessWithoutJsonShouldAnswer415Async
		// Arrange
		await using var factory = AutonomicsWebApplicationFactory.WithoutDatabase();
		using var client = CreateClient(factory);
		using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/autonomics/api/reprocess", UriKind.Relative)) { Content = Json("{}") };

		// Act
		using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldNotBe(HttpStatusCode.UnsupportedMediaType);
	}

	[Fact]
	public async Task EveryMappedEndpointShouldBeInTheInventoryAsync()
	{
		// Arrange
		await using var factory = new AutonomicsWebApplicationFactory();
		using var client = CreateClient(factory);
		var source = factory.Services.GetRequiredService<EndpointDataSource>();

		// Act
		var mapped = source.Endpoints.OfType<RouteEndpoint>()
			.Where(e => e.RoutePattern.RawText is not null)
			.SelectMany(e => (e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["*"]).Select(m => $"{m} {e.RoutePattern.RawText!.TrimStart('/')}"))
			.ToHashSet(StringComparer.Ordinal);
		var listed = Inventory.Select(e => $"{e.Method} {e.Pattern}").ToHashSet(StringComparer.Ordinal);

		// Assert
		var missing = mapped.Except(listed).Order(StringComparer.Ordinal).ToList();
		var extra = listed.Except(mapped).Order(StringComparer.Ordinal).ToList();
		(missing.Count + extra.Count).ShouldBe(0, $"Mapped but not in the inventory: [{string.Join(", ", missing)}]. In the inventory but not mapped: [{string.Join(", ", extra)}].");
	}

	[Theory]
	[MemberData(nameof(DatabaseRoutes))]
	public async Task EveryDatabaseRouteWithoutADatabaseShouldAnswer503Async(string method, string pattern, bool withPathBase)
	{
		// Arrange
		ArgumentNullException.ThrowIfNull(pattern);
		await using var factory = AutonomicsWebApplicationFactory.WithoutDatabase();
		using var client = CreateClient(factory);
		using var request = Build(method, pattern, withPathBase);

		// Act
		using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
		response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
	}

	[Theory]
	[InlineData("/autonomics/openapi/v1.json")]
	[InlineData("/openapi/v1.json")]
	public async Task EveryControllerRouteShouldBeInTheOpenApiDocumentAsync(string path)
	{
		// Arrange
		await using var factory = new AutonomicsWebApplicationFactory();
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var document = await response.Content.ReadFromJsonAsync<JsonObject>(TestContext.Current.CancellationToken);
		var paths = document!["paths"]!.AsObject();
		foreach (var entry in Inventory.Where(e => e.Controller))
		{
			// The document drops route constraints from a path ({activityId:long} becomes {activityId}); the inventory keeps the template as mapped.
			var documentPath = "/" + Regex.Replace(entry.Pattern, @"\{(\w+):[^}]+\}", "{$1}");
			var operations = paths[documentPath].ShouldNotBeNull($"{entry.Pattern} is missing from the OpenAPI paths.").AsObject();
			operations.Any(o => string.Equals(o.Key, entry.Method, StringComparison.OrdinalIgnoreCase)).ShouldBeTrue($"{entry.Method} {entry.Pattern} is missing from the OpenAPI document.");
		}
	}

	[Theory]
	[InlineData("/autonomics/openapi/v1.json")]
	[InlineData("/openapi/v1.json")]
	public async Task TheSettingsWritesShouldDeclareTheReprocessFailureInTheirOpenApiDocumentAsync(string path)
	{
		// Arrange
		await using var factory = new AutonomicsWebApplicationFactory();
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var document = await response.Content.ReadFromJsonAsync<JsonObject>(TestContext.Current.CancellationToken);
		var paths = document!["paths"]!.AsObject();
		foreach (var (method, pattern) in new[] { ("put", "api/settings"), ("post", "api/settings/hr-zones"), ("put", "api/settings/hr-zones/{validFrom}"), ("delete", "api/settings/hr-zones/{validFrom}") })
		{
			var operation = paths["/" + pattern]!.AsObject()[method]!.AsObject();
			operation["responses"]!.AsObject().ContainsKey("500").ShouldBeTrue($"{method.ToUpperInvariant()} {pattern} does not declare the reprocess-failure 500 in the OpenAPI document.");
		}
	}

	[Theory]
	[InlineData("/autonomics/livez")]
	[InlineData("/livez")]
	[InlineData("/autonomics/readyz")]
	[InlineData("/readyz")]
	[InlineData("/autonomics/healthz")]
	[InlineData("/healthz")]
	public async Task ProbesShouldAnswerUnderBothPathsAsync(string path)
	{
		// Arrange
		await using var factory = new AutonomicsWebApplicationFactory();
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBe("Healthy");
	}

	[Theory]
	[InlineData("/autonomics/health")]
	[InlineData("/health")]
	public async Task HealthShouldReportEveryCheckAsJsonAsync(string path)
	{
		// Arrange
		await using var factory = new AutonomicsWebApplicationFactory();
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		response.Content.Headers.ContentType?.MediaType.ShouldBe("application/json");
		var json = await response.Content.ReadFromJsonAsync<JsonObject>(TestContext.Current.CancellationToken);
		json.ShouldNotBeNull();
		json["status"]!.GetValue<string>().ShouldBe("Healthy");
		json["checks"]!.AsArray().Select(c => c!["name"]!.GetValue<string>()).ShouldContain("self");
	}

	[Theory]
	[InlineData("/autonomics")]
	[InlineData("")]
	public async Task ReadyzShouldFailWhenAReadyCheckFailsAsync(string prefix)
	{
		// Arrange
		await using var inner = new AutonomicsWebApplicationFactory();
		await using var factory = inner.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
			services.Configure<HealthCheckServiceOptions>(options =>
				options.Registrations.Add(new HealthCheckRegistration("dependency", _ => new FailingCheck(), failureStatus: null, tags: ["ready"])))));
		using var client = CreateClient(factory);

		// Act
		using var ready = await client.GetAsync(new Uri(prefix + "/readyz", UriKind.Relative), TestContext.Current.CancellationToken);
		using var live = await client.GetAsync(new Uri(prefix + "/livez", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		ready.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
		live.StatusCode.ShouldBe(HttpStatusCode.OK);
	}

	[Theory]
	[InlineData("/swagger", "/swagger/v1")]
	[InlineData("/autonomics/swagger", "/autonomics/swagger/v1")]
	public async Task SwaggerShouldRedirectToTheV1UiAsync(string path, string target)
	{
		// Arrange
		await using var factory = new AutonomicsWebApplicationFactory();
		using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });

		// Act
		using var response = await client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
		response.Headers.Location!.OriginalString.ShouldBe(target);
	}

	private static HttpClient CreateClient(WebApplicationFactory<Program> factory) =>
		factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

	private static HttpRequestMessage Build(string method, string pattern, bool withPathBase)
	{
		var path = (withPathBase ? "/autonomics/" : "/") + pattern.Replace("{validFrom}", "2017-01-01", StringComparison.Ordinal).Replace("{date}", "2017-01-01", StringComparison.Ordinal).Replace("{activityId:long}", "90000000011", StringComparison.Ordinal);
		var isRange = pattern is "api/throttle" or "api/throttle/history" or "api/summary" or "api/weekly" or "api/runs/comparisons" or "api/strength" or "api/activities" or "api/wellness" or "api/body" or "api/day-tags" or "api/export/markdown";
		var query = isRange ? Range : pattern == "api/body/goal" ? "?date=2026-12-09" : string.Empty;
		var request = new HttpRequestMessage(new HttpMethod(method), new Uri(path + query, UriKind.Relative));
		switch (pattern)
		{
			case "api/internal/sync/garmin":
				request.Headers.Add("X-Autonomics-Token", AutonomicsWebApplicationFactory.ApiToken);
				break;
			case "api/sync/garmin":
				request.Content = Json("{}");
				break;
			case "api/sync/garmin/backfill":
				request.Content = Json("""{"from":"2026-01-01"}""");
				break;
			case "api/auth/garmin/login":
				request.Content = Json("""{"password":"inventory-password"}""");
				break;
			case "api/auth/garmin/mfa":
				request.Content = Json("""{"challengeId":"inventory-challenge","code":"123456"}""");
				break;
			case "api/reprocess":
				request.Content = Json("""{"scope":"daily"}""");
				break;
			case "api/settings":
				request.Content = method == "PUT" ? Json(SettingsBody) : null;
				break;
			case "api/settings/hr-zones" or "api/settings/hr-zones/{validFrom}":
				request.Content = method is "GET" or "DELETE" ? null : Json(ZoneBody);
				break;
			case "api/day-tags/{date}":
				request.Content = Json("""{"tags":["illness"]}""");
				break;
			case "api/activities/{activityId:long}/workout-type":
				request.Content = Json("""{"workoutType":"threshold"}""");
				break;
			case "api/fitindex/uploads":
				request.Content = new StringContent(
					"--inventory\r\nContent-Disposition: form-data; name=\"file\"; filename=\"inventory.csv\"\r\nContent-Type: text/csv\r\n\r\na,b\n1,2\n\r\n--inventory--\r\n",
					new System.Net.Http.Headers.MediaTypeHeaderValue("multipart/form-data") { Parameters = { new System.Net.Http.Headers.NameValueHeaderValue("boundary", "inventory") } });
				break;
			default:
				break;
		}

		return request;
	}

	private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

	private sealed record Entry(string Method, string Pattern, bool NeedsDatabase, bool Controller);

	private sealed class FailingCheck : IHealthCheck
	{
		public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
			Task.FromResult(HealthCheckResult.Unhealthy("down"));
	}
}
