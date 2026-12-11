using System.Net;
using System.Text.Json.Nodes;

using Autonomics.Models;
using Autonomics.Testing;

using Microsoft.AspNetCore.Mvc.Testing;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

public sealed class WellnessComponentTests(PostgresFixture postgres)
{
	private const string Path = "/autonomics/api/wellness";

	private static readonly DateOnly Monday = new(2026, 12, 7);

	[Fact]
	public async Task GetWellnessShouldReturnTheStoredDaysOfAnInclusiveRangeAndLeaveMissingDaysAbsentAsync()
	{
		// Arrange: rows on Sunday, Monday, Wednesday (no Tuesday) and Thursday; the Wednesday has no VO2 max
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var sunday = RollupSeed.Day(Monday.AddDays(-1));
		sunday.Steps = 1;
		var monday = RollupSeed.Day(Monday);
		monday.Steps = 2000;
		monday.Vo2Max = 50.5m;
		var wednesday = RollupSeed.Day(Monday.AddDays(2));
		wednesday.Steps = 3000;
		var thursday = RollupSeed.Day(Monday.AddDays(3));
		thursday.Steps = 4;
		await RollupSeed.AddWellnessAsync(factory, wednesday, thursday, sunday, monday);

		// Act
		var json = await GetJsonAsync(client, "?from=2026-12-07&to=2026-12-09");

		// Assert
		json["from"]!.GetValue<string>().ShouldBe("2026-12-07");
		json["to"]!.GetValue<string>().ShouldBe("2026-12-09");
		var days = json["days"]!.AsArray();
		days.Select(d => d!["date"]!.GetValue<string>()).ToList().ShouldBe(["2026-12-07", "2026-12-09"]);
		days[0]!["steps"]!.GetValue<int>().ShouldBe(2000);
		days[0]!["vo2Max"]!.GetValue<decimal>().ShouldBe(50.5m);
		days[1]!["steps"]!.GetValue<int>().ShouldBe(3000);
		days[1]!["vo2Max"].ShouldBeNull();
		days[1]!["restingHrBpm"].ShouldBeNull();
		days[1]!["hrvStatus"].ShouldBeNull();
		days[0]!.AsObject().ContainsKey("trainingDeviceId").ShouldBeFalse();
		days[0]!.AsObject().ContainsKey("sourceEndpoints").ShouldBeFalse();
		days[0]!.AsObject().ContainsKey("projectorVersion").ShouldBeFalse();
		days[0]!.AsObject().ContainsKey("projectedAt").ShouldBeFalse();
	}

	[Fact]
	public async Task GetWellnessShouldReturnEveryMetricByDefaultAndEchoTheSortedKeysAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var day = RollupSeed.Day(Monday);
		day.Steps = 5;
		await RollupSeed.AddWellnessAsync(factory, day);
		var expected = typeof(DailyWellnessDto).GetProperties().Select(p => char.ToLowerInvariant(p.Name[0]) + p.Name[1..]).Where(n => n != "date").Order(StringComparer.Ordinal).ToList();

		// Act
		var plain = await GetJsonAsync(client, "?from=2026-12-07&to=2026-12-07");
		var empty = await GetJsonAsync(client, "?from=2026-12-07&to=2026-12-07&metrics=");

		// Assert
		expected.Count.ShouldBe(53);
		plain["metrics"]!.AsArray().Select(n => n!.GetValue<string>()).ToList().ShouldBe(expected);
		empty["metrics"]!.AsArray().Select(n => n!.GetValue<string>()).ToList().ShouldBe(expected);
		plain["days"]![0]!.AsObject().Select(p => p.Key).Order(StringComparer.Ordinal).ToList().ShouldBe([.. expected.Append("date").Order(StringComparer.Ordinal)]);
	}

	[Fact]
	public async Task GetWellnessShouldReturnOnlyTheSelectedMetricsFromRepeatedAndCommaSeparatedKeysAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var day = RollupSeed.Day(Monday);
		day.Steps = 5;
		day.Acwr = 1.2m;
		day.RestingHrBpm = 44;
		day.HrvStatus = "BALANCED";
		await RollupSeed.AddWellnessAsync(factory, day);

		// Act
		var json = await GetJsonAsync(client, "?from=2026-12-07&to=2026-12-07&metrics=steps,vo2Max&metrics=acwr&metrics=hrvStatus");

		// Assert
		json["metrics"]!.AsArray().Select(n => n!.GetValue<string>()).ToList().ShouldBe(["acwr", "hrvStatus", "steps", "vo2Max"]);
		var entry = json["days"]![0]!;
		entry["date"]!.GetValue<string>().ShouldBe("2026-12-07");
		entry["steps"]!.GetValue<int>().ShouldBe(5);
		entry["acwr"]!.GetValue<decimal>().ShouldBe(1.2m);
		entry["hrvStatus"]!.GetValue<string>().ShouldBe("BALANCED");
		entry["vo2Max"].ShouldBeNull();
		entry["restingHrBpm"].ShouldBeNull();
	}

	[Theory]
	[InlineData("bogus", "bogus")]
	[InlineData("steps,Steps", "Steps")]
	[InlineData("date", "date")]
	[InlineData("steps, vo2Max", " vo2Max")]
	public async Task GetWellnessShouldRefuseAnUnknownMetricKeyByNameAsync(string metrics, string unknown)
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?from=2026-12-07&to=2026-12-07&metrics={Uri.EscapeDataString(metrics)}", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
		response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
		var json = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
		json["errors"]!["metrics"]!.AsArray()[0]!.GetValue<string>().ShouldContain($"'{unknown}'");
	}

	[Theory]
	[InlineData("", "from")]
	[InlineData("?from=2026-12-07", "to")]
	[InlineData("?from=07.12.2026&to=2026-12-09", "from")]
	[InlineData("?from=2026-12-09&to=2026-12-07", "to")]
	public async Task GetWellnessShouldRefuseAMissingBadOrReversedRangeAsync(string query, string field)
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri(Path + query, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
		response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
		var json = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
		json["errors"]!.AsObject().ContainsKey(field).ShouldBeTrue();
	}

	[Fact]
	public async Task GetWellnessWithoutADatabaseShouldAnswer503Async()
	{
		// Arrange
		await using var factory = AutonomicsWebApplicationFactory.WithoutDatabase();
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?from=2026-12-07&to=2026-12-09", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
	}

	[Fact]
	public async Task GetWellnessShouldComputeTheVo2TrendOverTheWholeHistoryAndKeepOverlappingPhasesWholeAsync()
	{
		// Arrange: 60 daily readings from 2026-10-01: 48 flat for 20 days, then +0.5 every other day for 40 days
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var first = new DateOnly(2026, 10, 1);
		var rows = Enumerable.Range(0, 60).Select(i =>
		{
			var day = RollupSeed.Day(first.AddDays(i));
			day.Vo2Max = i < 20 ? 48m : 48m + (0.5m * (((i - 20) / 2) + 1));
			day.StressAvg = 30 + (i % 5);
			return day;
		}).ToArray();
		await RollupSeed.AddWellnessAsync(factory, rows);

		// Act: ask for a window in the rising part only
		var json = await GetJsonAsync(client, "?from=2026-11-10&to=2026-11-14&metrics=vo2Max");

		// Assert
		var trend = json["vo2Trend"]!;
		trend["days"]!.AsArray().Select(d => d!["date"]!.GetValue<string>()).ToList().ShouldBe(["2026-11-10", "2026-11-11", "2026-11-12", "2026-11-13", "2026-11-14"]);
		trend["days"]![0]!["vo2Max"]!.GetValue<decimal>().ShouldBe(48m + (0.5m * 11));
		var phases = trend["phases"]!.AsArray();
		var improvement = phases.Single(p => p!["kind"]!.GetValue<string>() == "improvement")!;
		improvement["start"]!.GetValue<string>().ShouldBe("2026-10-21");
		improvement["end"]!.GetValue<string>().ShouldBe("2026-11-29");
		improvement["days"]!.GetValue<int>().ShouldBe(40);
		phases.Select(p => p!["kind"]!.GetValue<string>()).ShouldNotContain("decline");
		phases.Count.ShouldBe(1);
		improvement["stressAvg"]!.GetValue<decimal>().ShouldBeGreaterThan(0m);
		improvement["hrvLastNightMsAvg"].ShouldBeNull();
		json["days"]![0]!["stressAvg"].ShouldBeNull();
	}

	[Fact]
	public async Task GetWellnessShouldOmitTheTrendWhenVo2MaxIsNotSelectedOrNoReadingExistsAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var withoutReading = RollupSeed.Day(Monday);
		withoutReading.Steps = 3;
		await RollupSeed.AddWellnessAsync(factory, withoutReading);

		// Act
		var none = await GetJsonAsync(client, "?from=2026-12-07&to=2026-12-07");
		var deselected = await GetJsonAsync(client, "?from=2026-12-07&to=2026-12-07&metrics=steps");
		var later = RollupSeed.Day(Monday.AddDays(1));
		later.Vo2Max = 50m;
		await RollupSeed.AddWellnessAsync(factory, later);
		var notSelected = await GetJsonAsync(client, "?from=2026-12-07&to=2026-12-08&metrics=steps");
		var selected = await GetJsonAsync(client, "?from=2026-12-07&to=2026-12-07&metrics=vo2Max");

		// Assert
		none["vo2Trend"].ShouldBeNull();
		deselected["vo2Trend"].ShouldBeNull();
		notSelected["vo2Trend"].ShouldBeNull();
		selected["vo2Trend"]!["days"]!.AsArray().ShouldBeEmpty();
		selected["vo2Trend"]!["phases"]!.AsArray().ShouldBeEmpty();
	}

	[Fact]
	public async Task GetWellnessShouldReadEveryColumnIntoItsOwnMemberAsync()
	{
		// Arrange: a distinct value per column, set by property name, so a swapped store mapping shows
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var names = typeof(DailyWellnessDto).GetProperties().Select(p => p.Name).Where(n => n != nameof(DailyWellnessDto.Date)).ToList();
		var day = RollupSeed.Day(Monday);
		for (var i = 0; i < names.Count; i++)
		{
			var property = day.GetType().GetProperty(names[i])!;
			var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
			property.SetValue(day, Convert.ChangeType((i + 1) * 3, type, System.Globalization.CultureInfo.InvariantCulture));
		}

		await RollupSeed.AddWellnessAsync(factory, day);

		// Act
		var json = await GetJsonAsync(client, "?from=2026-12-07&to=2026-12-07");

		// Assert
		var entry = json["days"]![0]!;
		for (var i = 0; i < names.Count; i++)
		{
			var key = char.ToLowerInvariant(names[i][0]) + names[i][1..];
			var value = entry[key]!;
			if (typeof(DailyWellnessDto).GetProperty(names[i])!.PropertyType == typeof(string))
			{
				value.GetValue<string>().ShouldBe(((i + 1) * 3).ToString(System.Globalization.CultureInfo.InvariantCulture), key);
			}
			else
			{
				value.GetValue<decimal>().ShouldBe((i + 1) * 3m, key);
			}
		}
	}

	private static async Task<JsonNode> GetJsonAsync(HttpClient client, string query)
	{
		using var response = await client.GetAsync(new Uri(Path + query, UriKind.Relative), TestContext.Current.CancellationToken);
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		return JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
	}

	private static HttpClient CreateClient(AutonomicsWebApplicationFactory factory) =>
		factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
}
