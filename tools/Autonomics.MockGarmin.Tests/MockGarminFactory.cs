using System.Net.Http.Headers;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace Autonomics.MockGarmin.Tests;

/// <summary>A MockGarmin app per test: quiet logs, a seeded token and a fake clock, so no state is shared.</summary>
internal sealed class MockGarminFactory : WebApplicationFactory<Program>
{
	public const string Token = "test-token";

	public string? SamplesPath { get; init; }

	/// <summary>Extra configuration, e.g. <c>MockGarmin:Auth:MfaRequired</c>.</summary>
	public IReadOnlyDictionary<string, string> Settings { get; init; } = new Dictionary<string, string>();

	public FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 12, 7, 8, 0, 0, TimeSpan.Zero));

	public HttpClient CreateAuthorizedClient(string token = Token)
	{
		var client = CreateClient();
		client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
		return client;
	}

	protected override void ConfigureWebHost(IWebHostBuilder builder)
	{
		ArgumentNullException.ThrowIfNull(builder);
		builder.UseSetting("MockGarmin:AccessToken", Token);
		if (SamplesPath is not null)
		{
			builder.UseSetting("MockGarmin:SamplesPath", SamplesPath);
		}

		foreach (var (key, value) in Settings)
		{
			builder.UseSetting(key, value);
		}

		builder.ConfigureLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));
		builder.ConfigureServices(services => services.Replace(ServiceDescriptor.Singleton<TimeProvider>(Time)));
	}
}
