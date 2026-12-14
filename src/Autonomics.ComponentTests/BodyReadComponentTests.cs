using System.Net;
using System.Text.Json.Nodes;

using Autonomics.Models;
using Autonomics.Testing;

using Microsoft.AspNetCore.Mvc.Testing;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

public sealed class BodyReadComponentTests(PostgresFixture postgres)
{
	private const string Path = "/autonomics/api/body";

	private static readonly DateOnly Monday = new(2026, 12, 7);

	[Fact]
	public async Task GetBodyShouldReturnEveryReadingOfTheRangeInTimeKindAndSeqOrderAsync()
	{
		// Arrange: a scale (seq 1) and a tape reading (seq 0) in the same second, so kind must order before seq; two scale readings in another, one outside the range on each side
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var before = RollupSeed.Body(Monday.AddDays(-1), 23, 0);
		var tape = RollupSeed.Body(Monday, 8, 0, "tape");
		tape.WaistCm = 81.5m;
		var scale = RollupSeed.Body(Monday, 8, 1);
		scale.WeightKg = 80.2m;
		var evening1 = RollupSeed.Body(Monday.AddDays(2), 19, 1);
		evening1.WeightKg = 79.9m;
		var evening0 = RollupSeed.Body(Monday.AddDays(2), 19, 0);
		evening0.WeightKg = 80.0m;
		var after = RollupSeed.Body(Monday.AddDays(3), 7, 0);
		await RollupSeed.AddBodyAsync(factory, before, tape, evening1, scale, evening0, after);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?from=2026-12-07&to=2026-12-09", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		response.Content.Headers.ContentType!.MediaType.ShouldBe("application/json");
		var rows = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!.AsArray();
		rows.Select(r => $"{r!["measuredLocal"]!.GetValue<string>()} {r["kind"]!.GetValue<string>()} {r["seq"]!.GetValue<int>()}").ToList().ShouldBe(
		[
			"2026-12-07T08:00:00 scale 1",
			"2026-12-07T08:00:00 tape 0",
			"2026-12-09T19:00:00 scale 0",
			"2026-12-09T19:00:00 scale 1",
		]);
		rows[0]!["date"]!.GetValue<string>().ShouldBe("2026-12-07");
		rows[0]!["weightKg"]!.GetValue<decimal>().ShouldBe(80.2m);
		rows[0]!["waistCm"].ShouldBeNull();
		rows[1]!["waistCm"]!.GetValue<decimal>().ShouldBe(81.5m);
		rows[1]!["weightKg"].ShouldBeNull();
		rows[0]!.AsObject().ContainsKey("uploadId").ShouldBeFalse();
		rows[0]!.AsObject().ContainsKey("projectorVersion").ShouldBeFalse();
		rows[0]!.AsObject().ContainsKey("projectedAt").ShouldBeFalse();
	}

	[Fact]
	public async Task GetBodyShouldReturnAnEmptyArrayWhenTheRangeHasNoReadingAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?from=2026-12-07&to=2026-12-09", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!.AsArray().ShouldBeEmpty();
	}

	[Theory]
	[InlineData("", "from")]
	[InlineData("?from=2026-12-07", "to")]
	[InlineData("?from=07.12.2026&to=2026-12-09", "from")]
	[InlineData("?from=2026-12-09&to=2026-12-07", "to")]
	public async Task GetBodyShouldRefuseAMissingBadOrReversedRangeAsync(string query, string field)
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
	public async Task GetBodyWithoutADatabaseShouldAnswer503Async()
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
	public async Task GetBodyShouldReadEveryColumnIntoItsOwnMemberAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var names = typeof(BodyMeasurementDto).GetProperties().Select(p => p.Name)
			.Except([nameof(BodyMeasurementDto.Kind), nameof(BodyMeasurementDto.MeasuredLocal), nameof(BodyMeasurementDto.Seq), nameof(BodyMeasurementDto.Date), nameof(BodyMeasurementDto.WeightTrendKg)]).ToList();
		var row = RollupSeed.Body(Monday, 8, 0);
		for (var i = 0; i < names.Count; i++)
		{
			row.GetType().GetProperty(names[i])!.SetValue(row, (i + 1) * 3m);
		}

		await RollupSeed.AddBodyAsync(factory, row);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?from=2026-12-07&to=2026-12-07", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		var entry = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!.AsArray().ShouldHaveSingleItem()!;
		names.Count.ShouldBe(26);
		for (var i = 0; i < names.Count; i++)
		{
			entry[char.ToLowerInvariant(names[i][0]) + names[i][1..]]!.GetValue<decimal>().ShouldBe((i + 1) * 3m, names[i]);
		}
	}

	[Fact]
	public async Task GetBodyShouldCarryTheWeightTrendFromReadingsBeforeTheRangeAsync()
	{
		// Arrange: 80.0 two weeks before the range, 82.0 on Monday: a trend over the range alone would start cold at 82.0
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var outside = RollupSeed.Body(Monday.AddDays(-14), 8, 0);
		outside.WeightKg = 80.0m;
		var scale = RollupSeed.Body(Monday, 8, 0);
		scale.WeightKg = 82.0m;
		var tape = RollupSeed.Body(Monday, 8, 0, "tape");
		tape.WaistCm = 81.5m;
		var weightless = RollupSeed.Body(Monday, 9, 0);
		var afterRange = RollupSeed.Body(Monday.AddDays(3), 8, 0);
		afterRange.WeightKg = 90.0m;
		await RollupSeed.AddBodyAsync(factory, outside, scale, tape, weightless, afterRange);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}?from=2026-12-07&to=2026-12-07", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		var rows = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!.AsArray();
		rows.Count.ShouldBe(3);
		rows.Select(r => r!["weightTrendKg"]?.GetValue<decimal>()).ToList().ShouldBe([81.0m, null, null]);
		rows.Select(r => r!["kind"]!.GetValue<string>()).ToList().ShouldBe(["scale", "tape", "scale"]);
	}

	[Fact]
	public async Task GetBodyLastShouldReturnTheLatestReadingOfDayTheKindAsync()
	{
		// Arrange: two scale readings and one tape reading; the scale answer names the later scale's day, the tape answer the tape's
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var tape = RollupSeed.Body(Monday, 8, 0, "tape");
		tape.WaistCm = 81.5m;
		var scale = RollupSeed.Body(Monday, 8, 1);
		scale.WeightKg = 80.2m;
		var later = RollupSeed.Body(Monday.AddDays(2), 19, 0);
		later.WeightKg = 79.9m;
		await RollupSeed.AddBodyAsync(factory, tape, scale, later);

		// Act
		using var tapeResponse = await client.GetAsync(new Uri($"{Path}/last?kind=tape", UriKind.Relative), TestContext.Current.CancellationToken);
		using var scaleResponse = await client.GetAsync(new Uri($"{Path}/last?kind=scale", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		tapeResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
		var tapeAnswer = JsonNode.Parse(await tapeResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
		tapeAnswer["kind"]!.GetValue<string>().ShouldBe("tape");
		tapeAnswer["date"]!.GetValue<string>().ShouldBe("2026-12-07");
		scaleResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
		var scaleAnswer = JsonNode.Parse(await scaleResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
		scaleAnswer["kind"]!.GetValue<string>().ShouldBe("scale");
		scaleAnswer["date"]!.GetValue<string>().ShouldBe("2026-12-09");
	}

	[Fact]
	public async Task GetBodyLastShouldReturnNullDateWhenTheKindHasNoReadingAsync()
	{
		// Arrange: only scale readings exist
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		var scale = RollupSeed.Body(Monday, 8, 0);
		scale.WeightKg = 80.2m;
		await RollupSeed.AddBodyAsync(factory, scale);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}/last?kind=tape", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var answer = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
		answer["kind"]!.GetValue<string>().ShouldBe("tape");
		answer["date"].ShouldBeNull();
	}

	[Theory]
	[InlineData("")]
	[InlineData("?kind=")]
	[InlineData("?kind=banana")]
	[InlineData("?kind=Scale")]
	public async Task GetBodyLastShouldRejectAnUnknownKindAsync(string query)
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);

		// Act
		using var response = await client.GetAsync(new Uri($"{Path}/last{query}", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
		response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
		var json = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
		json["errors"]!.AsObject().ContainsKey("kind").ShouldBeTrue();
	}

	private static HttpClient CreateClient(AutonomicsWebApplicationFactory factory) =>
		factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
}
