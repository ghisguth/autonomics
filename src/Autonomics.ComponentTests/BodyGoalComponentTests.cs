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
		var weights = new[] { 80.0m, 79.5m, 79.0m, 78.5m, 78.0m };
		var fatFree = new[] { 64.0m, 63.7m, 63.4m, 63.1m, 62.8m };
		await RollupSeed.AddBodyAsync(factory, [.. weights.Select((weight, i) =>
		{
			var row = RollupSeed.Body(First.AddDays(i * 7), 7, 0);
			row.WeightKg = weight;
			row.FatFreeKg = fatFree[i];
			return row;
		})]);

		// A PUT that changes the rules reprocesses activities, and the raw LOCK TABLE fails in memory: keep the stored rules and change only the targets.
		using var settingsResponse = await client.GetAsync(new Uri("/autonomics/api/settings", UriKind.Relative), TestContext.Current.CancellationToken);
		settingsResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
		var settings = JsonNode.Parse(await settingsResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!.AsObject();
		settings["targets"] = JsonNode.Parse("""{"weightMinKg":70,"weightMaxKg":72,"leanMassFloorKg":58}""");
		using var put = await client.PutAsJsonAsync(new Uri("/autonomics/api/settings", UriKind.Relative), settings, TestContext.Current.CancellationToken);
		put.StatusCode.ShouldBe(HttpStatusCode.OK);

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

	private static HttpClient CreateClient(AutonomicsWebApplicationFactory factory) =>
		factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
}
