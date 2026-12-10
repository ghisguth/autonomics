using Autonomics.Garmin.Auth;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace Autonomics.Garmin.Tests;

/// <summary>A MockGarmin app per test with a fake clock. Each auth session gets its own cookie jar over the in-memory server, so no socket is opened.</summary>
internal sealed class MockGarminAuthFactory : WebApplicationFactory<Program>
{
	/// <summary>The access token the mock accepts from the start (<c>MockGarmin:AccessToken</c>), for the Connect tests.</summary>
	public const string SeededAccessToken = "seeded-access-token";

	public FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 12, 7, 8, 0, 0, TimeSpan.Zero));

	/// <summary>All three Garmin hosts, served by the mock from one origin.</summary>
	/// <returns>The base URLs.</returns>
	public GarminBaseUrls BaseUrls()
	{
		var origin = Server.BaseAddress;
		return new GarminBaseUrls { Sso = origin, DiAuth = origin, ConnectApi = origin };
	}

	public GarminAuthClient CreateAuthClient() => new(BaseUrls(), CreateSessionHandler, Time);

	public HttpMessageHandler CreateSessionHandler() => new CookieContainerHandler { InnerHandler = Server.CreateHandler() };

	protected override void ConfigureWebHost(IWebHostBuilder builder)
	{
		ArgumentNullException.ThrowIfNull(builder);
		builder.UseSetting("MockGarmin:AccessToken", SeededAccessToken);
		builder.ConfigureLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));
		builder.ConfigureServices(services => services.Replace(ServiceDescriptor.Singleton<TimeProvider>(Time)));
	}
}
