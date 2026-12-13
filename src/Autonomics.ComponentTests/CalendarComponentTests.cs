using System.Net;
using System.Text.Json.Nodes;

using Autonomics.Models;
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
		var statusBody = await ReadAsync(status);
		statusBody["timeZone"]!.GetValue<string>().ShouldBe("Europe/Berlin");
		statusBody["nextScheduledSyncAt"]!.GetValue<string>().ShouldBe("2026-12-10T04:30:00+00:00");
	}

	[Fact]
	public async Task SyncWindowShouldEndOnTodayInTheConfiguredZoneAsync()
	{
		// Arrange: 23:30 UTC on the 9th is the 10th in Berlin, so the run's window ends on the 10th.
		await using var harness = await SyncHarness.CreateAsync(postgres, timeZone: "Europe/Berlin");
		harness.Time.SetUtcNow(new DateTimeOffset(2026, 12, 9, 23, 30, 0, TimeSpan.Zero));

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Succeeded);
		(await harness.ReadAsync($"SELECT window_to FROM sync_runs WHERE id = {run.Id}")).ShouldBe([new DateOnly(2026, 12, 10)]);
	}

	[Fact]
	public async Task ExportShouldPrintTheConfiguredZoneAndTakeTodayInItAsync()
	{
		// Arrange: 23:30 UTC on the 9th is 00:30 on the 10th in Berlin.
		var connection = await postgres.CreateDatabaseAsync();
		var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 9, 23, 30, 0, TimeSpan.Zero));
		await using var parent = new AutonomicsWebApplicationFactory(connection, time);
		await using var berlin = parent.WithWebHostBuilder(builder => builder.UseSetting("Calendar:TimeZone", "Europe/Berlin"));
		using var client = CreateClient(berlin);

		// Act
		using var response = await client.GetAsync(new Uri("/autonomics/api/export/markdown?from=2026-12-09&to=2026-12-10", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
		text.ShouldContain("**Generated:** 2026-12-10 00:30 +01:00 (Europe/Berlin)");
		text.ShouldContain("### Today (2026-12-10)");
	}

	// passes-at-base: M6.32 is a test-only determinism fix; the validator contract it locks exists at Base, and the red proof is the falsifier's neutered-validator experiment.
	[Theory]
	[InlineData("Mars/Olympus")]
	[InlineData("")]
	public async Task HostStartShouldFailWithTheKeyAndTheValueWhenTheZoneIsUnknownOrBlankAsync(string zone)
	{
		// Arrange: the factory builds the host without starting it, so the test drives the start and asserts the
		// host's own failure, not the exception the factory's failure-time disposal lets win under parallel load.
		using var factory = new UnstartedHostFactory(builder => builder.UseSetting("Calendar:TimeZone", zone));
		var host = factory.BuildHost();

		// Act
		var error = await Should.ThrowAsync<OptionsValidationException>(() => host.StartAsync(TestContext.Current.CancellationToken));

		// Assert
		error.Message.ShouldContain("Calendar:TimeZone");
		error.Message.ShouldContain($"'{zone}'");
	}

	// passes-at-base: M6.32 is a test-only determinism fix; the validator contract it locks exists at Base, and the red proof is the falsifier's neutered-validator experiment.
	[Fact]
	public async Task HostStartShouldFailWhenTheZoneIsMissingAsync()
	{
		// Arrange: a null setting removes the factory's value.
		using var factory = new UnstartedHostFactory(builder => builder.UseSetting("Calendar:TimeZone", null));
		var host = factory.BuildHost();

		// Act
		var error = await Should.ThrowAsync<OptionsValidationException>(() => host.StartAsync(TestContext.Current.CancellationToken));

		// Assert
		error.Message.ShouldContain("Calendar:TimeZone");
	}

	private static async Task<JsonNode> ReadAsync(HttpResponseMessage response) =>
		JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;

	private static HttpClient CreateClient(WebApplicationFactory<Program> factory) =>
		factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
}
