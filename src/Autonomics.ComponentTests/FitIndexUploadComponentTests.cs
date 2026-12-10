using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;

using Autonomics.Testing;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Time.Testing;

using Npgsql;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

/// <summary>The FitIndex upload when a stored historical file cannot be used by the projection that follows it.</summary>
public sealed class FitIndexUploadComponentTests(PostgresFixture postgres)
{
	private const string UploadPath = "/autonomics/api/fitindex/uploads";
	private const string IntegrityProblemType = "urn:autonomics:problem:reprocess-integrity";
	private const string StoredContent = "STORED-FILE-CONTENT-MARKER";

	private const string ScaleHeader = "Time of Measurement,Weight(kg),BMI,Body Fat(%),Fat-free Body Weight(kg),Subcutaneous Fat(%),Visceral Fat,Body Water(%),Skeletal Muscle(%),Muscle Mass(kg),Bone Mass(kg),Protein(%),BMR(kcal),Metabolic Age,Remarks";

	private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));

	[Fact]
	public async Task UploadShouldAnswerAProblemWhenAStoredFileCannotBeProjectedAsync()
	{
		// Arrange: a stored file that does not parse and has no span, so the projection after the upload must read it and fail.
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
		var storedId = await InsertBrokenUploadAsync(connection);
		var csv = ScaleHeader + "\n\"03/01/2026, 07:10:00\",82,24.5,21.0,60.0,--,8,55.0,40.0,30.0,3.0,17.0,1700,35,--\n";

		// Act
		using var response = await UploadAsync(client, [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(csv)]);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
		response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
		var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
		var problem = JsonNode.Parse(text)!;
		problem["type"]!.GetValue<string>().ShouldBe(IntegrityProblemType);
		problem["detail"]!.GetValue<string>().ShouldBe($"Stored FitIndex upload {storedId} cannot be parsed.");
		text.ShouldNotContain(StoredContent);
		text.ShouldNotContain("Exception");
	}

	private static async Task<HttpResponseMessage> UploadAsync(HttpClient client, byte[] bytes)
	{
		using var content = new MultipartFormDataContent();
		using var file = new ByteArrayContent(bytes);
		file.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
		content.Add(file, "file", "scale.csv");
		return await client.PostAsync(new Uri(UploadPath, UriKind.Relative), content, TestContext.Current.CancellationToken);
	}

	private static async Task<long> InsertBrokenUploadAsync(string connection)
	{
		var token = TestContext.Current.CancellationToken;
		await using var source = new NpgsqlConnection(connection);
		await source.OpenAsync(token);
		await using var command = new NpgsqlCommand(
			"INSERT INTO fitindex_uploads (kind, filename, raw_csv, sha256, uploaded_at) VALUES ('scale', 'x.csv', @csv, 'broken', @at) RETURNING id",
			source);
		command.Parameters.AddWithValue("csv", StoredContent);
		command.Parameters.AddWithValue("at", new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero));
		return (long)(await command.ExecuteScalarAsync(token))!;
	}
}
