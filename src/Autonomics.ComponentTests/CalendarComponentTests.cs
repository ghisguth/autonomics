using System.Net;
using System.Text.Json.Nodes;

using Autonomics.Testing;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

/// <summary>The calendar zone is configuration: <c>Calendar:TimeZone</c> decides "today", and a bad value stops the host from starting.</summary>
public sealed class CalendarComponentTests(PostgresFixture postgres)
{
	[Fact]
	public async Task GetThrottleWithoutADateShouldTakeTodayInTheConfiguredZoneAsync()
	{
		// Arrange: 23:30 UTC on the 9th is the 9th in Los Angeles and already the 10th in Berlin.
		var connection = await postgres.CreateDatabaseAsync();
		var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 9, 23, 30, 0, TimeSpan.Zero));
		await using var parent = new AutonomicsWebApplicationFactory(connection, time);
		await using var berlin = parent.WithWebHostBuilder(builder => builder.UseSetting("Calendar:TimeZone", "Europe/Berlin"));
		using var berlinClient = CreateClient(berlin);
		using var losAngelesClient = CreateClient(parent);

		// Act
		using var inBerlin = await berlinClient.GetAsync(new Uri("/autonomics/api/throttle", UriKind.Relative), TestContext.Current.CancellationToken);
		using var inLosAngeles = await losAngelesClient.GetAsync(new Uri("/autonomics/api/throttle", UriKind.Relative), TestContext.Current.CancellationToken);
		using var status = await berlinClient.GetAsync(new Uri("/autonomics/api/status", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		inBerlin.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await ReadAsync(inBerlin))["date"]!.GetValue<string>().ShouldBe("2026-12-10");
		(await ReadAsync(inLosAngeles))["date"]!.GetValue<string>().ShouldBe("2026-12-09");
		(await ReadAsync(status))["timeZone"]!.GetValue<string>().ShouldBe("Europe/Berlin");
	}

	[Theory]
	[InlineData("Mars/Olympus")]
	[InlineData("")]
	public void HostStartShouldFailWithTheKeyAndTheValueWhenTheZoneIsUnknownOrBlank(string zone)
	{
		// Arrange
		using var parent = new AutonomicsWebApplicationFactory();
		using var bad = parent.WithWebHostBuilder(builder => builder.UseSetting("Calendar:TimeZone", zone));

		// Act
		var error = Should.Throw<OptionsValidationException>(() => bad.CreateClient());

		// Assert
		error.Message.ShouldContain("Calendar:TimeZone");
		error.Message.ShouldContain($"'{zone}'");
	}

	[Fact]
	public void HostStartShouldFailWhenTheZoneIsMissing()
	{
		// Arrange: a null setting removes the factory's value.
		using var parent = new AutonomicsWebApplicationFactory();
		using var bad = parent.WithWebHostBuilder(builder => builder.UseSetting("Calendar:TimeZone", null));

		// Act
		var error = Should.Throw<OptionsValidationException>(() => bad.CreateClient());

		// Assert
		error.Message.ShouldContain("Calendar:TimeZone");
	}

	private static async Task<JsonNode> ReadAsync(HttpResponseMessage response) =>
		JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;

	private static HttpClient CreateClient(WebApplicationFactory<Program> factory) =>
		factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
}
