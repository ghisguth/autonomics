using System.Net;
using System.Text.Json.Nodes;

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

	[Fact]
	public async Task DailySummaryShouldServeTheSampleForTheRequestedDayAsync()
	{
		await using var factory = new QuietFactory();
		using var client = factory.CreateClient();

		using var response = await client.GetAsync(new Uri("/usersummary-service/usersummary/daily/2026-12-06", UriKind.Relative), TestContext.Current.CancellationToken);

		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = await response.Content.ReadFromJsonAsync<JsonObject>(TestContext.Current.CancellationToken);
		json.ShouldNotBeNull();
		json["calendarDate"]!.GetValue<string>().ShouldBe("2026-12-06");
		json["totalSteps"]!.GetValue<int>().ShouldBe(8421);
	}

	[Fact]
	public async Task DailySummaryShouldRejectABadDateAsync()
	{
		await using var factory = new QuietFactory();
		using var client = factory.CreateClient();

		using var response = await client.GetAsync(new Uri("/usersummary-service/usersummary/daily/yesterday", UriKind.Relative), TestContext.Current.CancellationToken);

		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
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
