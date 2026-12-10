using System.Net;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;

using Shouldly;

using Xunit;

namespace Autonomics.MockGarmin.Tests;

public sealed class MockGarminTests
{
	[Fact]
	public async Task HealthShouldAnswerAsync()
	{
		await using var factory = new QuietFactory();
		using var client = factory.CreateClient();

		using var response = await client.GetAsync(new Uri("/health", UriKind.Relative), TestContext.Current.CancellationToken);

		response.StatusCode.ShouldBe(HttpStatusCode.OK);
	}

	private sealed class QuietFactory : WebApplicationFactory<Program>
	{
		protected override void ConfigureWebHost(IWebHostBuilder builder)
		{
			ArgumentNullException.ThrowIfNull(builder);
			builder.ConfigureLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));
		}
	}
}
