using System.Net;
using System.Text;
using System.Text.Json.Nodes;

using Autonomics.Testing;

using Microsoft.AspNetCore.Mvc.Testing;

using Npgsql;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

/// <summary>The user-entered day tags end to end: real Postgres (the shared fixture), HTTP in and rows out; the tags are user input, so a reprocess never touches them.</summary>
public sealed class DayTagsComponentTests(PostgresFixture postgres)
{
	private const string PathBase = "/autonomics/api/day-tags";
	private const string Range = "?from=2026-11-19&to=2026-11-22";

	[Fact]
	public async Task PutDayTagsShouldStoreTheDaysTagsInEnumOrderAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);

		// Act
		using var first = await SendPutAsync(client, PathBase + "/2026-11-20", """{"tags":["race","alcohol","illness"]}""");
		using var second = await SendPutAsync(client, PathBase + "/2026-11-22", """{"tags":["fast"]}""");
		using var get = await client.GetAsync(new Uri(PathBase + Range, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		first.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await ReadAsync(first))!.ToJsonString().ShouldBe("""{"date":"2026-11-20","tags":["illness","alcohol","race"]}""");
		second.StatusCode.ShouldBe(HttpStatusCode.OK);
		get.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await ReadAsync(get))!.ToJsonString().ShouldBe("""[{"date":"2026-11-20","tags":["illness","alcohol","race"]},{"date":"2026-11-22","tags":["fast"]}]""");
		var rows = await QueryTagsAsync(connection);
		rows.Count.ShouldBe(4);
		rows[0].ShouldBe(("2026-11-20", "alcohol"));
	}

	[Fact]
	public async Task PutDayTagsShouldReplaceTheDaysTagsAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);

		// Act
		using var first = await SendPutAsync(client, PathBase + "/2026-11-20", """{"tags":["illness","travel"]}""");
		using var replaced = await SendPutAsync(client, PathBase + "/2026-11-20", """{"tags":["injury"]}""");
		using var afterReplace = await client.GetAsync(new Uri(PathBase + Range, UriKind.Relative), TestContext.Current.CancellationToken);
		using var cleared = await SendPutAsync(client, PathBase + "/2026-11-20", """{"tags":[]}""");
		using var afterClear = await client.GetAsync(new Uri(PathBase + Range, UriKind.Relative), TestContext.Current.CancellationToken);
		using var duplicated = await SendPutAsync(client, PathBase + "/2026-11-20", """{"tags":["illness","illness"]}""");

		// Assert
		first.StatusCode.ShouldBe(HttpStatusCode.OK);
		replaced.StatusCode.ShouldBe(HttpStatusCode.OK);
		afterReplace.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await ReadAsync(afterReplace))!.ToJsonString().ShouldBe("""[{"date":"2026-11-20","tags":["injury"]}]""");
		cleared.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await ReadAsync(cleared))!.ToJsonString().ShouldBe("""{"date":"2026-11-20","tags":[]}""");
		afterClear.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await ReadAsync(afterClear))!.ToJsonString().ShouldBe("[]");
		duplicated.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await ReadAsync(duplicated))!.ToJsonString().ShouldBe("""{"date":"2026-11-20","tags":["illness"]}""");
	}

	[Fact]
	public async Task DayTagsShouldSurviveAReprocessAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);
		using var put = await SendPutAsync(client, PathBase + "/2026-11-20", """{"tags":["illness"]}""");
		put.StatusCode.ShouldBe(HttpStatusCode.OK);

		// Act
		using var content = new StringContent("{}", Encoding.UTF8, "application/json");
		using var reprocess = await client.PostAsync(new Uri("/autonomics/api/reprocess", UriKind.Relative), content, TestContext.Current.CancellationToken);
		using var get = await client.GetAsync(new Uri(PathBase + Range, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		reprocess.StatusCode.ShouldBe(HttpStatusCode.OK);
		get.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await ReadAsync(get))!.ToJsonString().ShouldBe("""[{"date":"2026-11-20","tags":["illness"]}]""");
	}

	[Theory]
	[InlineData("2026-13-01", """{"tags":["illness"]}""", "date", "Must be a date (yyyy-MM-dd).")]
	[InlineData("1899-12-31", """{"tags":["illness"]}""", "date", "Must be a year between 1900 and 2200.")]
	[InlineData("2026-11-20", """{"tags":["flu"]}""", null, null)]
	[InlineData("2026-11-20", """{"tags":[9]}""", "tags", "Must list only illness, travel, alcohol, injury, race or fast.")]
	[InlineData("2026-11-20", "{}", "tags", "Is required.")]
	[InlineData("2026-11-20", """{"tags":null}""", "tags", "Is required.")]
	public async Task PutDayTagsShouldRejectABadRequestAsync(string date, string body, string? field, string? message)
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);

		// Act
		using var put = await SendPutAsync(client, PathBase + "/" + date, body);
		using var get = await client.GetAsync(new Uri(PathBase + "?from=2026-11-01&to=2026-11-30", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		put.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
		put.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/problem+json");
		if (field is not null)
		{
			var problem = await ReadAsync(put);
			problem!["errors"]![field]!.AsArray()[0]!.GetValue<string>().ShouldBe(message);
		}

		get.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await ReadAsync(get))!.ToJsonString().ShouldBe("[]");
	}

	[Fact]
	public async Task GetDayTagsShouldRejectABadRangeAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection);
		using var client = CreateClient(factory);

		// Act
		using var bad = await client.GetAsync(new Uri(PathBase + "?from=2026-13-01&to=2026-11-30", UriKind.Relative), TestContext.Current.CancellationToken);
		using var reversed = await client.GetAsync(new Uri(PathBase + "?from=2026-11-30&to=2026-11-01", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		bad.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
		(await ReadAsync(bad))!["errors"]!["from"]!.AsArray()[0]!.GetValue<string>().ShouldBe("Must be a date (yyyy-MM-dd).");
		reversed.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
		(await ReadAsync(reversed))!["errors"]!["to"]!.AsArray()[0]!.GetValue<string>().ShouldBe("Must not be before from.");
	}

	[Fact]
	public async Task TheDayTagsTableShouldRejectAnUnknownTagAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var source = NpgsqlDataSource.Create(connection);
		await using var command = source.CreateCommand("INSERT INTO day_tags (date, tag) VALUES ('2026-11-20', 'flu')");

		// Act
		var error = await Should.ThrowAsync<PostgresException>(async () => await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken));

		// Assert
		error.SqlState.ShouldBe("23514");
	}

	private static async Task<HttpResponseMessage> SendPutAsync(HttpClient client, string path, string body)
	{
		using var content = new StringContent(body, Encoding.UTF8, "application/json");
		return await client.PutAsync(new Uri(path, UriKind.Relative), content, TestContext.Current.CancellationToken);
	}

	private static Task<JsonNode?> ReadAsync(HttpResponseMessage response) =>
		response.Content.ReadFromJsonAsync<JsonNode>(TestContext.Current.CancellationToken);

	private static async Task<List<(string Date, string Tag)>> QueryTagsAsync(string connection)
	{
		await using var source = NpgsqlDataSource.Create(connection);
		await using var command = source.CreateCommand("SELECT date::text, tag FROM day_tags ORDER BY date, tag");
		await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
		var rows = new List<(string, string)>();
		while (await reader.ReadAsync(TestContext.Current.CancellationToken))
		{
			rows.Add((reader.GetString(0), reader.GetString(1)));
		}

		return rows;
	}

	private static HttpClient CreateClient(AutonomicsWebApplicationFactory factory) =>
		factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
}
