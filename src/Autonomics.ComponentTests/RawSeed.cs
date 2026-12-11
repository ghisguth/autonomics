using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;

using Autonomics.Storage;
using Autonomics.Storage.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

/// <summary>Raw inputs for the component tests that start from raw rows: daily payloads, the committed activity samples, and FitIndex uploads through the API.</summary>
internal static class RawSeed
{
	public const string ScaleHeader = "Time of Measurement,Weight(kg),BMI,Body Fat(%),Fat-free Body Weight(kg),Subcutaneous Fat(%),Visceral Fat,Body Water(%),Skeletal Muscle(%),Muscle Mass(kg),Bone Mass(kg),Protein(%),BMR(kcal),Metabolic Age,Remarks";
	public const string TapeHeader = "Time of Measurement,Neck(cm),Shoulder(cm),Chest(cm),Waist(cm),Abdomen(cm),Hip(cm),L-Biceps(cm),R-Biceps(cm),L-Thigh(cm),R-Thigh(cm),L-Calf(cm),R-Calf(cm),Waist–Hip Ratio";

	public static string Scale(string time, string weight) => $"\"{time}\",{weight},24.5,21.0,60.0,--,8,55.0,40.0,30.0,3.0,17.0,1700,35,";

	public static string Tape(string time, string neck) => $"\"{time}\",{neck},--,100.0,85,--,95.5,31,31.5,55,55.5,36,36.5,0.85";

	public static byte[] Utf8WithBom(string text) => [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(text)];

	public static async Task UploadAsync(HttpClient client, byte[] bytes)
	{
		using var content = new MultipartFormDataContent();
		using var file = new ByteArrayContent(bytes);
		file.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
		content.Add(file, "file", "export.csv");
		using var response = await client.PostAsync(new Uri("/autonomics/api/fitindex/uploads", UriKind.Relative), content, TestContext.Current.CancellationToken);
		response.StatusCode.ShouldBe(HttpStatusCode.Created);
	}

	public static async Task SeedActivityAsync(string main, AutonomicsWebApplicationFactory factory, long id)
	{
		var token = TestContext.Current.CancellationToken;
		var zip = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Samples", $"{id}.zip"), token);
		var meta = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Samples", $"{id}_meta.json"), token);
		var sha = Convert.ToHexStringLower(SHA256.HashData(zip));
		var start = DateTime.Parse(System.Text.Json.JsonElement.Parse(meta).GetProperty("startTimeLocal").GetString()!, CultureInfo.InvariantCulture);
		await using (var database = new NpgsqlConnection(main))
		{
			await database.OpenAsync(token);
			await using var command = new NpgsqlCommand(
				"INSERT INTO garmin_activity_raw (activity_id, meta, fit_sha256, start_time_local, fetched_at, source) VALUES (@id, @meta::jsonb, @sha, @start, @fetched, 'archive')",
				database);
			command.Parameters.AddWithValue("id", id);
			command.Parameters.AddWithValue("meta", meta);
			command.Parameters.AddWithValue("sha", sha);
			command.Parameters.AddWithValue("start", start);
			command.Parameters.AddWithValue("fetched", new DateTimeOffset(2026, 12, 9, 9, 0, 0, TimeSpan.Zero));
			await command.ExecuteNonQueryAsync(token);
		}

		await using var blobs = await factory.Services.GetRequiredService<IDbContextFactory<BlobDbContext>>().CreateDbContextAsync(token);
		blobs.ActivityFitBlobs.Add(new ActivityFitBlobEntity { ActivityId = id, Sha256 = sha, ZipBytes = zip, CreatedAt = new DateTimeOffset(2026, 12, 9, 9, 0, 0, TimeSpan.Zero) });
		await blobs.SaveChangesAsync(token);
	}

	public static async Task UpsertRawAsync(string connection, DateOnly date, string endpoint, string payload)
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
}
