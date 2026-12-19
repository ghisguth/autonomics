using System.Net;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

public sealed class SpaCachingComponentTests : IDisposable
{
	private const string Immutable = "public, max-age=31536000, immutable";

	private readonly string _webRoot = Path.Combine(Path.GetTempPath(), "autonomics-tests", $"spa-caching-{Guid.NewGuid():N}");

	public SpaCachingComponentTests()
	{
		Directory.CreateDirectory(Path.Combine(_webRoot, "assets"));
		File.WriteAllText(Path.Combine(_webRoot, "index.html"), "<!doctype html><title>spa</title>");
		File.WriteAllText(Path.Combine(_webRoot, "assets", "index-abc123.js"), "console.log(1);");
		File.WriteAllText(Path.Combine(_webRoot, "robots.txt"), "User-agent: *");
		File.WriteAllText(Path.Combine(_webRoot, "sw.js"), "self.skipWaiting();");
		File.WriteAllText(Path.Combine(_webRoot, "manifest.webmanifest"), "{\"name\":\"Autonomics\"}");
		File.WriteAllText(Path.Combine(_webRoot, "workbox-abc123.js"), "// workbox");
		File.WriteAllBytes(Path.Combine(_webRoot, "apple-touch-icon.png"), [0x89, 0x50, 0x4E, 0x47]);
	}

	public void Dispose() => Directory.Delete(_webRoot, recursive: true);

	[Theory]
	[InlineData("/autonomics/")]
	[InlineData("/autonomics/wellness")]
	[InlineData("/autonomics/index.html")]
	public async Task IndexHtmlShouldBeNoCacheAsync(string path)
	{
		// Arrange
		await using var baseFactory = new AutonomicsWebApplicationFactory();
		await using var factory = baseFactory.WithWebHostBuilder(builder => builder.UseWebRoot(_webRoot));
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		response.Headers.CacheControl.ShouldNotBeNull().ToString().ShouldBe("no-cache");
	}

	[Fact]
	public async Task HashedAssetShouldBeImmutableAsync()
	{
		// Arrange
		await using var baseFactory = new AutonomicsWebApplicationFactory();
		await using var factory = baseFactory.WithWebHostBuilder(builder => builder.UseWebRoot(_webRoot));
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri("/autonomics/assets/index-abc123.js", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		response.Headers.CacheControl.ShouldNotBeNull().ToString().ShouldBe(Immutable);
	}

	[Fact]
	public async Task OtherStaticFileAndUnknownApiRouteShouldKeepDefaultHeadersAsync()
	{
		// Arrange
		await using var baseFactory = new AutonomicsWebApplicationFactory();
		await using var factory = baseFactory.WithWebHostBuilder(builder => builder.UseWebRoot(_webRoot));
		using var client = CreateClient(factory);

		// Act
		using var file = await client.GetAsync(new Uri("/autonomics/robots.txt", UriKind.Relative), TestContext.Current.CancellationToken);
		using var api = await client.GetAsync(new Uri("/autonomics/api/nope", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		file.StatusCode.ShouldBe(HttpStatusCode.OK);
		file.Headers.CacheControl.ShouldBeNull();
		api.StatusCode.ShouldBe(HttpStatusCode.NotFound);
		api.Headers.CacheControl.ShouldBeNull();
	}

	[Fact]
	public async Task ServiceWorkerManifestWorkboxAndIconShouldHaveExpectedHeadersAsync()
	{
		// Arrange
		await using var baseFactory = new AutonomicsWebApplicationFactory();
		await using var factory = baseFactory.WithWebHostBuilder(builder => builder.UseWebRoot(_webRoot));
		using var client = CreateClient(factory);

		// Act
		using var sw = await client.GetAsync(new Uri("/autonomics/sw.js", UriKind.Relative), TestContext.Current.CancellationToken);
		using var manifest = await client.GetAsync(new Uri("/autonomics/manifest.webmanifest", UriKind.Relative), TestContext.Current.CancellationToken);
		using var workbox = await client.GetAsync(new Uri("/autonomics/workbox-abc123.js", UriKind.Relative), TestContext.Current.CancellationToken);
		using var icon = await client.GetAsync(new Uri("/autonomics/apple-touch-icon.png", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		sw.StatusCode.ShouldBe(HttpStatusCode.OK);
		sw.Headers.CacheControl.ShouldNotBeNull().ToString().ShouldBe("no-cache");
		sw.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("text/javascript");

		manifest.StatusCode.ShouldBe(HttpStatusCode.OK);
		manifest.Headers.CacheControl.ShouldNotBeNull().ToString().ShouldBe("no-cache");
		manifest.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/manifest+json");

		workbox.StatusCode.ShouldBe(HttpStatusCode.OK);
		workbox.Headers.CacheControl.ShouldNotBeNull().ToString().ShouldBe(Immutable);

		icon.StatusCode.ShouldBe(HttpStatusCode.OK);
		icon.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("image/png");
	}

	private static HttpClient CreateClient(WebApplicationFactory<Program> factory) => factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
}
