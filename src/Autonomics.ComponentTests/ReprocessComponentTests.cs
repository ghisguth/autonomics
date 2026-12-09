using System.Net;
using System.Text;
using System.Text.Json.Nodes;

using Autonomics.Testing;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Time.Testing;

using Npgsql;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

/// <summary>The reprocess endpoint end to end: real Postgres (the shared fixture), invented payloads inserted directly, HTTP in and rows out.</summary>
public sealed class ReprocessComponentTests(PostgresFixture postgres)
{
	private const string ReprocessPath = "/autonomics/api/reprocess";

	private static readonly DateOnly Day1 = new(2026, 3, 1);
	private static readonly DateOnly Day2 = new(2026, 3, 2);
	private static readonly DateOnly Day3 = new(2026, 3, 3);
	private static readonly DateOnly Day4 = new(2026, 3, 4);

	private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));

	[Fact]
	public async Task ReprocessDailyShouldProjectEveryRawDayAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await SeedThreeDaysAsync(connection);
		await UpsertRawAsync(connection, Day4, "floors", """{"floorsAscended": 4}""");
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);

		// Act
		using var response = await PostAsync(client, """{"scope":"daily"}""");

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = await ReadAsync(response);
		json["from"].ShouldBeNull();
		json["to"].ShouldBeNull();
		json["dailyWellnessRows"]!.GetValue<int>().ShouldBe(3);
		var rows = await ReadRowsAsync(connection);
		rows.Select(r => r.Date).ShouldBe([Day1, Day2, Day3]);
		var first = rows[0];
		first.RestingHr.ShouldBe(52);
		first.ReadinessScore.ShouldBe(71);
		first.RecoveryTimeH.ShouldBe(84.0m);
		first.Steps.ShouldBe(8000);
		first.SourceEndpoints.ShouldBe(["rhr_day", "stats_and_body", "training_readiness"]);
		rows[1].HydrationMl.ShouldBe(1500m);
		rows[1].RestingHr.ShouldBeNull();
		rows[2].SleepS.ShouldBe(27000);
		rows.ShouldAllBe(r => r.ProjectorVersion == 1 && r.ProjectedAt == _time.GetUtcNow());
	}

	[Fact]
	public async Task ReprocessShouldReplaceAChangedDayAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await SeedThreeDaysAsync(connection);
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		using var first = await PostAsync(client, "{}");
		_time.Advance(TimeSpan.FromHours(1));
		await UpsertRawAsync(connection, Day1, "rhr_day", RestingHr(48));
		await UpsertRawAsync(connection, Day2, "hydration", """{"valueInML": 2500}""");
		await DeleteRawAsync(connection, Day3);

		// Act
		using var second = await PostAsync(client, """{"from":"2026-03-02","to":"2026-03-03"}""");

		// Assert
		first.StatusCode.ShouldBe(HttpStatusCode.OK);
		second.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = await ReadAsync(second);
		json["from"]!.GetValue<string>().ShouldBe("2026-03-02");
		json["to"]!.GetValue<string>().ShouldBe("2026-03-03");
		json["dailyWellnessRows"]!.GetValue<int>().ShouldBe(1);
		var rows = await ReadRowsAsync(connection);
		rows.Select(r => r.Date).ShouldBe([Day1, Day2]);
		rows[0].RestingHr.ShouldBe(52);
		rows[1].HydrationMl.ShouldBe(2500m);
		rows[1].ProjectedAt.ShouldBe(_time.GetUtcNow());
	}

	[Fact]
	public async Task ReprocessTwiceShouldGiveIdenticalRowsAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await SeedThreeDaysAsync(connection);
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);

		// Act
		using var first = await PostAsync(client, "{}");
		var before = await HashRowsAsync(connection);
		_time.Advance(TimeSpan.FromHours(1));
		using var second = await PostAsync(client, "{}");
		var after = await HashRowsAsync(connection);

		// Assert
		first.StatusCode.ShouldBe(HttpStatusCode.OK);
		second.StatusCode.ShouldBe(HttpStatusCode.OK);
		after.ShouldBe(before);
		(await ReadRowsAsync(connection)).ShouldAllBe(r => r.ProjectedAt == _time.GetUtcNow());
	}

	[Fact]
	public async Task ReprocessRunsAtTheSameTimeShouldNotCollideAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await SeedThreeDaysAsync(connection);
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);

		// Act
		var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => PostAsync(client, "{}")));

		// Assert
		try
		{
			responses.ShouldAllBe(r => r.StatusCode == HttpStatusCode.OK);
			(await ReadRowsAsync(connection)).Count.ShouldBe(3);
		}
		finally
		{
			foreach (var response in responses)
			{
				response.Dispose();
			}
		}
	}

	[Theory]
	[InlineData("""{"from":"2026-03-04","to":"2026-03-01"}""")]
	[InlineData("""{"scope":"weekly"}""")]
	[InlineData("""{"scope":7}""")]
	public async Task ReprocessShouldRejectAnInvalidRequestAsync(string body)
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await SeedThreeDaysAsync(connection);
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);

		// Act
		using var response = await PostAsync(client, body);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
		response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
		(await ReadRowsAsync(connection)).ShouldBeEmpty();
	}

	[Theory]
	[InlineData("")]
	[InlineData("{}")]
	public async Task ReprocessShouldTreatAnEmptyBodyAsEverythingAsync(string body)
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await SeedThreeDaysAsync(connection);
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);

		// Act
		using var response = await PostAsync(client, body);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await ReadAsync(response))["dailyWellnessRows"]!.GetValue<int>().ShouldBe(3);
		(await ReadRowsAsync(connection)).Count.ShouldBe(3);
	}

	[Fact]
	public async Task ReprocessWithoutADatabaseShouldReturn503Async()
	{
		// Arrange
		await using var factory = AutonomicsWebApplicationFactory.WithoutDatabase();
		using var client = CreateClient(factory);

		// Act
		using var response = await PostAsync(client, """{"scope":"daily"}""");

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
		response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
	}

	private static string RestingHr(int value) =>
		"""{"allMetrics":{"metricsMap":{"WELLNESS_RESTING_HEART_RATE":[{"value":""" + $"{value}.0" + "}]}}}";

	private static HttpClient CreateClient(AutonomicsWebApplicationFactory factory) =>
		factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

	private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string body)
	{
		using var content = new StringContent(body, Encoding.UTF8, "application/json");
		return await client.PostAsync(new Uri(ReprocessPath, UriKind.Relative), content, TestContext.Current.CancellationToken);
	}

	private static async Task<JsonObject> ReadAsync(HttpResponseMessage response) =>
		(await response.Content.ReadFromJsonAsync<JsonObject>(TestContext.Current.CancellationToken))!;

	private static async Task SeedThreeDaysAsync(string connection)
	{
		// The readiness list is oldest first: the projector must take the entry with the greatest timestamp.
		await UpsertRawAsync(connection, Day1, "rhr_day", RestingHr(52));
		await UpsertRawAsync(
			connection,
			Day1,
			"training_readiness",
			"""[{"timestamp":"2026-03-01T06:00:00.0","score":40,"recoveryTime":1234},{"timestamp":"2026-03-01T14:00:00.0","score":71,"recoveryTime":5040}]""");
		await UpsertRawAsync(connection, Day1, "stats_and_body", """{"totalSteps": 8000}""");
		await UpsertRawAsync(connection, Day2, "hydration", """{"valueInML": 1500}""");
		await UpsertRawAsync(connection, Day3, "sleep", """{"dailySleepDTO":{"sleepTimeSeconds":27000}}""");
	}

	private static async Task UpsertRawAsync(string connection, DateOnly date, string endpoint, string payload)
	{
		await using var source = new NpgsqlConnection(connection);
		await source.OpenAsync(TestContext.Current.CancellationToken);
		await using var command = new NpgsqlCommand(
			"INSERT INTO garmin_daily_raw (date, endpoint, payload, fetched_at, source) VALUES (@date, @endpoint, @payload::jsonb, @fetched, 'archive') "
			+ "ON CONFLICT (date, endpoint) DO UPDATE SET payload = excluded.payload, fetched_at = excluded.fetched_at",
			source);
		command.Parameters.AddWithValue("date", date);
		command.Parameters.AddWithValue("endpoint", endpoint);
		command.Parameters.AddWithValue("payload", payload);
		command.Parameters.AddWithValue("fetched", new DateTimeOffset(2026, 12, 9, 9, 0, 0, TimeSpan.Zero));
		await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
	}

	private static async Task DeleteRawAsync(string connection, DateOnly date)
	{
		await using var source = new NpgsqlConnection(connection);
		await source.OpenAsync(TestContext.Current.CancellationToken);
		await using var command = new NpgsqlCommand("DELETE FROM garmin_daily_raw WHERE date = @date", source);
		command.Parameters.AddWithValue("date", date);
		await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
	}

	private static async Task<string> HashRowsAsync(string connection)
	{
		await using var source = new NpgsqlConnection(connection);
		await source.OpenAsync(TestContext.Current.CancellationToken);
		await using var command = new NpgsqlCommand("SELECT md5(string_agg((to_jsonb(d) - 'projected_at')::text, ',' ORDER BY date)) FROM daily_wellness d", source);
		return (string)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
	}

	private static async Task<List<WellnessRow>> ReadRowsAsync(string connection)
	{
		await using var source = new NpgsqlConnection(connection);
		await source.OpenAsync(TestContext.Current.CancellationToken);
		await using var command = new NpgsqlCommand(
			"SELECT date, resting_hr_bpm, readiness_score, recovery_time_h, steps, hydration_ml, sleep_s, source_endpoints, projector_version, projected_at FROM daily_wellness ORDER BY date",
			source);
		await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
		var rows = new List<WellnessRow>();
		while (await reader.ReadAsync(TestContext.Current.CancellationToken))
		{
			var token = TestContext.Current.CancellationToken;
			rows.Add(new WellnessRow(
				await reader.GetFieldValueAsync<DateOnly>(0, token),
				await reader.GetFieldValueAsync<int?>(1, token),
				await reader.GetFieldValueAsync<int?>(2, token),
				await reader.GetFieldValueAsync<decimal?>(3, token),
				await reader.GetFieldValueAsync<int?>(4, token),
				await reader.GetFieldValueAsync<decimal?>(5, token),
				await reader.GetFieldValueAsync<int?>(6, token),
				await reader.GetFieldValueAsync<string[]>(7, token),
				await reader.GetFieldValueAsync<int>(8, token),
				await reader.GetFieldValueAsync<DateTimeOffset>(9, token)));
		}

		return rows;
	}

	private sealed record WellnessRow(
		DateOnly Date,
		int? RestingHr,
		int? ReadinessScore,
		decimal? RecoveryTimeH,
		int? Steps,
		decimal? HydrationMl,
		int? SleepS,
		string[] SourceEndpoints,
		int ProjectorVersion,
		DateTimeOffset ProjectedAt);
}
