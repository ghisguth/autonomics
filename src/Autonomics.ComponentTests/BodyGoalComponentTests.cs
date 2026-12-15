using System.Net;
using System.Text.Json.Nodes;

using Microsoft.AspNetCore.Mvc.Testing;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

public sealed class BodyGoalComponentTests
{
	private const string Path = "/autonomics/api/body/goal";

	private static readonly DateOnly First = new(2026, 11, 2);

	[Fact]
	public async Task GetGoalShouldEvaluateTheStoredReadingsAgainstTheTargetsAsync()
	{
		// Arrange
		await using var factory = new AutonomicsWebApplicationFactory();
		using var client = CreateClient(factory);
		await SeedCutReadingsAsync(factory);
		await SetTargetsAsync(client);

		// Act
		using var response = await client.GetAsync(new Uri(Path + "?date=2026-11-30", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var goal = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!.AsObject();
		goal["bandPosition"]!.GetValue<string>().ShouldBe("above");
		goal["leanStatus"]!.GetValue<string>().ShouldBe("losingLean");
		goal["weightRateKgPerWeek"]!.GetValue<decimal>().ShouldBe(-0.50m);
		goal["bandEta"]!.GetValue<string>().ShouldBe("2027-03-07");
		goal["targets"]!["leanMassFloorKg"]!.GetValue<decimal>().ShouldBe(58m);
	}

	[Fact]
	public async Task GetGoalShouldUseOnlyScaleReadingsWithAWeightAsync()
	{
		// Arrange: the cut readings, plus a weightless scale row and a tape row that carries a weight
		await using var factory = new AutonomicsWebApplicationFactory();
		using var client = CreateClient(factory);
		await SeedCutReadingsAsync(factory);
		var weightless = RollupSeed.Body(new DateOnly(2026, 11, 10), 7, 0);
		var tape = RollupSeed.Body(First, 8, 0, "tape");
		tape.WeightKg = 99.9m;
		await RollupSeed.AddBodyAsync(factory, weightless, tape);
		await SetTargetsAsync(client);

		// Act
		using var response = await client.GetAsync(new Uri(Path + "?date=2026-11-30", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var goal = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!.AsObject();
		goal["bandPosition"]!.GetValue<string>().ShouldBe("above");
		goal["weightRateKgPerWeek"]!.GetValue<decimal>().ShouldBe(-0.50m);
		goal["leanStatus"]!.GetValue<string>().ShouldBe("losingLean");
	}

	[Theory]
	[InlineData("?date=not-a-date")]
	[InlineData("?date=1899-12-31")]
	public async Task GetGoalShouldRejectABadOrUnsupportedDateAsync(string query)
	{
		// Arrange
		await using var factory = new AutonomicsWebApplicationFactory();
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri(Path + query, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
		var json = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
		json["errors"]!["date"].ShouldNotBeNull();
	}

	[Fact]
	public async Task GetGoalShouldRequireADateAsync()
	{
		// Arrange
		await using var factory = new AutonomicsWebApplicationFactory();
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri(Path, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
		var json = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
		json["errors"]!["date"]![0]!.GetValue<string>().ShouldBe("Is required (yyyy-MM-dd).");
	}

	private static Task SeedCutReadingsAsync(AutonomicsWebApplicationFactory factory)
	{
		var weights = new[] { 80.0m, 79.5m, 79.0m, 78.5m, 78.0m };
		var fatFree = new[] { 64.0m, 63.7m, 63.4m, 63.1m, 62.8m };
		var rows = weights.Select((weight, i) =>
		{
			var row = RollupSeed.Body(First.AddDays(i * 7), 7, 0);
			row.WeightKg = weight;
			row.FatFreeKg = fatFree[i];
			return row;
		}).ToList();
		return RollupSeed.AddBodyAsync(factory, [.. rows]);
	}

	private static async Task SetTargetsAsync(HttpClient client)
	{
		// A PUT that changes the rules reprocesses activities, and the raw LOCK TABLE fails in memory: keep the stored rules and change only the targets.
		using var settingsResponse = await client.GetAsync(new Uri("/autonomics/api/settings", UriKind.Relative), TestContext.Current.CancellationToken);
		settingsResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
		var settings = JsonNode.Parse(await settingsResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!.AsObject();
		settings["targets"] = JsonNode.Parse("""{"weightMinKg":70,"weightMaxKg":72,"leanMassFloorKg":58}""");
		using var put = await client.PutAsJsonAsync(new Uri("/autonomics/api/settings", UriKind.Relative), settings, TestContext.Current.CancellationToken);
		put.StatusCode.ShouldBe(HttpStatusCode.OK);
	}

	private static HttpClient CreateClient(AutonomicsWebApplicationFactory factory) =>
		factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
}
