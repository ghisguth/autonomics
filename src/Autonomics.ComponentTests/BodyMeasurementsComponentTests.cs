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

/// <summary>
/// The FitIndex upload and the body projection end to end: real Postgres (the shared fixture), invented CSVs, HTTP in and rows
/// out. The upload names below are invented; none of them may reach the database, a response or a log.
/// </summary>
public sealed class BodyMeasurementsComponentTests(PostgresFixture postgres)
{
	private const string UploadPath = "/autonomics/api/fitindex/uploads";
	private const string ReprocessPath = "/autonomics/api/reprocess";
	private const string InventedName = "FITINDEX-Test Person.csv";
	private const string ProblemType = "urn:autonomics:problem:fitindex-csv-invalid";

	private const string ScaleHeader = "Time of Measurement,Weight(kg),BMI,Body Fat(%),Fat-free Body Weight(kg),Subcutaneous Fat(%),Visceral Fat,Body Water(%),Skeletal Muscle(%),Muscle Mass(kg),Bone Mass(kg),Protein(%),BMR(kcal),Metabolic Age,Remarks";
	private const string TapeHeader = "Time of Measurement,Neck(cm),Shoulder(cm),Chest(cm),Waist(cm),Abdomen(cm),Hip(cm),L-Biceps(cm),R-Biceps(cm),L-Thigh(cm),R-Thigh(cm),L-Calf(cm),R-Calf(cm),Waist–Hip Ratio";

	private const string R1 = "03/01/2026, 07:10:00";
	private const string R2 = "03/01/2026, 18:30:00";
	private const string R3 = "03/02/2026, 07:05:00";
	private const string R4 = "03/03/2026, 07:15:00";

	private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));

	[Fact]
	public async Task UploadShouldStoreTheFileVerbatimAndProjectEveryReadingAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		var bytes = Utf8WithBom(Csv(ScaleHeader, Scale(R3, "80.0"), Scale(R2, "81.5", "--"), Scale(R1, "82", "21.5"), Scale(R4, "79.5")));

		// Act
		using var response = await UploadAsync(client, bytes);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.Created);
		var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
		text.ShouldNotContain("Test Person");
		var json = JsonNode.Parse(text)!;
		var sha = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes));
		json["uploadId"]!.GetValue<long>().ShouldBeGreaterThan(0);
		json["kind"]!.GetValue<string>().ShouldBe("scale");
		json["filename"]!.GetValue<string>().ShouldBe($"scale-{sha[..12]}.csv");
		json["sha256"]!.GetValue<string>().ShouldBe(sha);
		json["alreadyStored"]!.GetValue<bool>().ShouldBeFalse();
		json["readings"]!.GetValue<int>().ShouldBe(4);
		json["bodyMeasurementRows"]!.GetValue<int>().ShouldBe(4);

		var uploads = await ReadUploadsAsync(connection);
		var upload = uploads.ShouldHaveSingleItem();
		upload.Id.ShouldBe(json["uploadId"]!.GetValue<long>());
		upload.Kind.ShouldBe("scale");
		upload.Filename.ShouldBe($"scale-{sha[..12]}.csv");
		upload.RawCsv.ShouldBe(Encoding.UTF8.GetString(bytes));
		upload.RawCsv[0].ShouldBe('﻿');
		upload.Sha256.ShouldBe(sha);
		upload.UploadedAt.ShouldBe(_time.GetUtcNow());
		(upload.Filename + upload.RawCsv).ShouldNotContain("Test Person");

		var rows = await ReadRowsAsync(connection);
		rows.Select(r => r.MeasuredLocal).ShouldBe([At(2026, 3, 1, 7, 10), At(2026, 3, 1, 18, 30), At(2026, 3, 2, 7, 5), At(2026, 3, 3, 7, 15)]);
		rows.Select(r => r.Date).ShouldBe([new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 2), new DateOnly(2026, 3, 3)]);
		rows.Select(r => r.WeightKg).ShouldBe([82m, 81.5m, 80.0m, 79.5m]);
		rows.Select(r => r.BodyFatPercent).ShouldBe([21.5m, null, 21.0m, 21.0m]);
		rows.ShouldAllBe(r => r.Kind == "scale" && r.Seq == 0 && r.UploadId == upload.Id && r.ProjectorVersion == 2 && r.ProjectedAt == _time.GetUtcNow() && r.NeckCm == null);
	}

	[Fact]
	public async Task UploadingATapeFileShouldProjectItsColumnsAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		var bytes = Utf8WithBom(Csv(TapeHeader, Tape(R1, "38.5"), Tape(R3, "38")));

		// Act
		using var response = await UploadAsync(client, bytes);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.Created);
		(await ReadAsync(response))["kind"]!.GetValue<string>().ShouldBe("tape");
		var rows = await ReadRowsAsync(connection);
		rows.Select(r => (r.Kind, r.NeckCm, r.WeightKg)).ShouldBe([("tape", 38.5m, null), ("tape", 38m, null)]);
		rows.ShouldAllBe(r => r.WaistHipRatio == 0.85m);
	}

	[Fact]
	public async Task UploadingTheSameFileTwiceShouldChangeNothingAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		var bytes = Utf8WithBom(Csv(ScaleHeader, Scale(R1, "82"), Scale(R2, "81")));
		using var first = await UploadAsync(client, bytes);
		var before = await ReadUploadsAsync(connection);
		_time.Advance(TimeSpan.FromDays(1));

		// Act
		using var second = await UploadAsync(client, bytes, "FITINDEX-Other Name.csv");

		// Assert
		first.StatusCode.ShouldBe(HttpStatusCode.Created);
		second.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = await ReadAsync(second);
		json["alreadyStored"]!.GetValue<bool>().ShouldBeTrue();
		json["uploadId"]!.GetValue<long>().ShouldBe(before.Single().Id);
		json["bodyMeasurementRows"]!.GetValue<int>().ShouldBe(2);
		var after = await ReadUploadsAsync(connection);
		after.ShouldBe(before);
		(await ReadRowsAsync(connection)).Count.ShouldBe(2);
	}

	[Fact]
	public async Task OverlappingUploadsShouldLetTheNewestWinInsideItsSpanAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		using var older = await UploadAsync(client, Utf8WithBom(Csv(ScaleHeader, Scale(R3, "80", "20.0"), Scale(R2, "81", "21.0"), Scale(R1, "82", "22.0"))));
		_time.Advance(TimeSpan.FromDays(1));

		// Act: the newer export spans R2..R4, so it decides R2 and R3 and R1 stays with the older file.
		using var newer = await UploadAsync(client, Utf8WithBom(Csv(ScaleHeader, Scale(R4, "79"), Scale(R3, "80", "20.0"), Scale(R2, "83", "--"))));

		// Assert
		older.StatusCode.ShouldBe(HttpStatusCode.Created);
		newer.StatusCode.ShouldBe(HttpStatusCode.Created);
		var olderId = (await ReadAsync(older))["uploadId"]!.GetValue<long>();
		var newerId = (await ReadAsync(newer))["uploadId"]!.GetValue<long>();
		var rows = await ReadRowsAsync(connection);
		rows.Select(r => (r.WeightKg, r.BodyFatPercent, r.UploadId)).ShouldBe(
			[(82m, 22.0m, olderId), (83m, null, newerId), (80m, 20.0m, newerId), (79m, 21.0m, newerId)]);
		rows.ShouldAllBe(r => r.ProjectedAt == _time.GetUtcNow());
	}

	[Fact]
	public async Task AReadingDeletedFromTheNewestFullExportShouldDisappearAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		using var older = await UploadAsync(client, Utf8WithBom(Csv(ScaleHeader, Scale(R3, "80"), Scale(R2, "81"), Scale(R1, "82"))));
		_time.Advance(TimeSpan.FromDays(1));

		// Act: the newer full export lacks R2, which lies inside its span, and ends later (the rank is the last reading).
		using var newer = await UploadAsync(client, Utf8WithBom(Csv(ScaleHeader, Scale(R4, "79"), Scale(R3, "80.5"), Scale(R1, "82.5"))));

		// Assert
		newer.StatusCode.ShouldBe(HttpStatusCode.Created);
		var newerJson = await ReadAsync(newer);
		var newerId = newerJson["uploadId"]!.GetValue<long>();
		newerJson["bodyMeasurementRows"]!.GetValue<int>().ShouldBe(3);
		var rows = await ReadRowsAsync(connection);
		rows.Select(r => (r.MeasuredLocal, r.WeightKg, r.UploadId)).ShouldBe([(At(2026, 3, 1, 7, 10), 82.5m, newerId), (At(2026, 3, 2, 7, 5), 80.5m, newerId), (At(2026, 3, 3, 7, 15), 79m, newerId)]);
		(await ReadUploadsAsync(connection)).Count.ShouldBe(2);
	}

	[Fact]
	public async Task AReadingOlderThanAPartialExportsSpanShouldStayAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		using var older = await UploadAsync(client, Utf8WithBom(Csv(ScaleHeader, Scale(R3, "80"), Scale(R2, "81"), Scale(R1, "82"))));
		_time.Advance(TimeSpan.FromDays(1));

		// Act: the newer partial export spans R3..R4 only.
		using var newer = await UploadAsync(client, Utf8WithBom(Csv(ScaleHeader, Scale(R4, "79"), Scale(R3, "80.5"))));

		// Assert
		var olderId = (await ReadAsync(older))["uploadId"]!.GetValue<long>();
		var newerId = (await ReadAsync(newer))["uploadId"]!.GetValue<long>();
		var rows = await ReadRowsAsync(connection);
		rows.Select(r => (r.WeightKg, r.UploadId)).ShouldBe([(82m, olderId), (81m, olderId), (80.5m, newerId), (79m, newerId)]);
	}

	[Fact]
	public async Task IdenticalSameSecondReadingsShouldCollapseAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);

		// Act
		using var response = await UploadAsync(client, Utf8WithBom(Csv(ScaleHeader, Scale(R1, "82"), Scale(R1, "82"), Scale(R2, "81"))));

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.Created);
		(await ReadAsync(response))["readings"]!.GetValue<int>().ShouldBe(2);
		var rows = await ReadRowsAsync(connection);
		rows.Select(r => (r.Seq, r.WeightKg)).ShouldBe([(0, 82m), (0, 81m)]);
	}

	[Fact]
	public async Task DifferingSameSecondReadingsShouldBothBeKeptInFileOrderAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);

		// Act: the file is newest first, so the 81.5 row is listed before the 82 row.
		using var response = await UploadAsync(client, Utf8WithBom(Csv(ScaleHeader, Scale(R2, "80"), Scale(R1, "81.5"), Scale(R1, "82"))));

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.Created);
		(await ReadAsync(response))["bodyMeasurementRows"]!.GetValue<int>().ShouldBe(3);
		var rows = await ReadRowsAsync(connection);
		rows.Select(r => (r.MeasuredLocal, r.Seq, r.WeightKg)).ShouldBe([(At(2026, 3, 1, 7, 10), 0, 81.5m), (At(2026, 3, 1, 7, 10), 1, 82m), (At(2026, 3, 1, 18, 30), 0, 80m)]);
	}

	[Fact]
	public async Task LocalTimestampsShouldBeStoredAsWrittenAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		const string gap = "03/08/2026, 02:30:00";
		const string repeated = "11/01/2026, 01:30:00";

		// Act
		using var first = await UploadAsync(client, Utf8WithBom(Csv(ScaleHeader, Scale(repeated, "80"), Scale(gap, "81"))));
		_time.Advance(TimeSpan.FromHours(1));
		using var second = await UploadAsync(client, Utf8WithBom(Csv(ScaleHeader, Scale("11/02/2026, 07:00:00", "79"), Scale(repeated, "80.1"))));

		// Assert
		first.StatusCode.ShouldBe(HttpStatusCode.Created);
		second.StatusCode.ShouldBe(HttpStatusCode.Created);
		var rows = await ReadRowsAsync(connection);
		rows.Select(r => (r.MeasuredLocal, r.WeightKg)).ShouldBe([(At(2026, 3, 8, 2, 30), 81m), (At(2026, 11, 1, 1, 30), 80.1m), (At(2026, 11, 2, 7, 0), 79m)]);
	}

	[Theory]
	[InlineData("empty")]
	[InlineData("invalid-utf8")]
	[InlineData("both-kinds")]
	[InlineData("neither-kind")]
	[InlineData("missing-column")]
	[InlineData("unknown-column")]
	[InlineData("iso-timestamp")]
	[InlineData("wrong-cell-count")]
	[InlineData("abc")]
	[InlineData("nul-in-remarks")]
	public async Task UploadShouldRejectAnInvalidFileAsync(string name)
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);

		// A trace id that contains "abc" on purpose: the problem body carries it, and the assertions must not depend on it.
		client.DefaultRequestHeaders.Add("traceparent", "00-0abc1abc2abc3abc4abc5abc6abc7abc-abcabcabcabcabca-00");

		// Act
		using var response = await UploadAsync(client, InvalidFile(name));

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
		response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
		var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
		var problem = JsonNode.Parse(text)!.AsObject();
		problem["type"]!.GetValue<string>().ShouldBe(ProblemType);
		problem["traceId"].ShouldNotBeNull();
		problem.Remove("traceId");
		var described = problem.ToJsonString();
		described.ShouldNotContain("Test Person");
		described.ShouldNotContain("abc");
		(await ReadUploadsAsync(connection)).ShouldBeEmpty();
		(await ReadRowsAsync(connection)).ShouldBeEmpty();
	}

	[Fact]
	public async Task UploadWithoutAFileFieldShouldBeRejectedAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		using var form = new MultipartFormDataContent();
		using var other = new StringContent("x");
		form.Add(other, "other");

		// Act
		using var response = await client.PostAsync(new Uri(UploadPath, UriKind.Relative), form, TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
		response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
		JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!["type"]!.GetValue<string>().ShouldBe(ProblemType);
		(await ReadUploadsAsync(connection)).ShouldBeEmpty();
	}

	[Fact]
	public async Task UploadOverFiveMebibytesShouldBeRefusedAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		var bytes = new byte[(5 * 1024 * 1024) + 1];
		Array.Fill(bytes, (byte)'a');

		// Act
		using var response = await UploadAsync(client, bytes);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
		(await ReadUploadsAsync(connection)).ShouldBeEmpty();
	}

	[Fact]
	public async Task UploadOverFiveMebibytesShouldBeRefusedWithA413OnARealServerAsync()
	{
		// Arrange: Kestrel enforces the request limits that the in-process test server ignores.
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		factory.UseKestrel(0);
		factory.StartServer();
		using var client = factory.CreateClient();

		// Waiting for 100-continue lets the client read Kestrel's early refusal instead of failing to write the rest of the body.
		client.DefaultRequestHeaders.ExpectContinue = true;
		var bytes = new byte[6 * 1024 * 1024];
		Array.Fill(bytes, (byte)'a');

		// Act
		using var response = await UploadAsync(client, bytes);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
		(await ReadUploadsAsync(connection)).ShouldBeEmpty();
	}

	[Fact]
	public async Task ReprocessBodyShouldRebuildIdenticalRowsAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		using var upload = await UploadAsync(client, Utf8WithBom(Csv(ScaleHeader, Scale(R4, "79"), Scale(R3, "80"), Scale(R2, "81"), Scale(R1, "82"))));
		var before = await HashRowsAsync(connection);
		_time.Advance(TimeSpan.FromHours(1));

		// Act
		await SetEveryWeightToOneAsync(connection);
		await DeleteTheSecondDayAsync(connection);
		using var scoped = await PostAsync(client, """{"scope":"body"}""");
		var afterScoped = await HashRowsAsync(connection);
		await SetEveryWeightToOneAsync(connection);
		using var unscoped = await PostAsync(client, "{}");

		// Assert
		upload.StatusCode.ShouldBe(HttpStatusCode.Created);
		scoped.StatusCode.ShouldBe(HttpStatusCode.OK);
		var scopedJson = await ReadAsync(scoped);
		scopedJson["bodyMeasurementRows"]!.GetValue<int>().ShouldBe(4);
		scopedJson["dailyWellnessRows"].ShouldBeNull();
		afterScoped.ShouldBe(before);
		unscoped.StatusCode.ShouldBe(HttpStatusCode.OK);
		var unscopedJson = await ReadAsync(unscoped);
		unscopedJson["bodyMeasurementRows"]!.GetValue<int>().ShouldBe(4);
		unscopedJson["dailyWellnessRows"]!.GetValue<int>().ShouldBe(0);
		(await HashRowsAsync(connection)).ShouldBe(before);
		(await ReadRowsAsync(connection)).ShouldAllBe(r => r.ProjectedAt == _time.GetUtcNow());
	}

	[Fact]
	public async Task ReprocessBodyWithARangeShouldTouchOnlyRowsDatedInItAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		using var upload = await UploadAsync(client, Utf8WithBom(Csv(ScaleHeader, Scale(R4, "79"), Scale(R3, "80"), Scale(R2, "81"), Scale(R1, "82"))));
		await SetEveryWeightToOneAsync(connection);

		// Act
		using var response = await PostAsync(client, """{"scope":"body","from":"2026-03-02","to":"2026-03-02"}""");

		// Assert
		upload.StatusCode.ShouldBe(HttpStatusCode.Created);
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = await ReadAsync(response);
		json["bodyMeasurementRows"]!.GetValue<int>().ShouldBe(1);
		json["from"]!.GetValue<string>().ShouldBe("2026-03-02");
		(await ReadRowsAsync(connection)).Select(r => r.WeightKg).ShouldBe([1m, 1m, 80m, 1m]);
	}

	[Fact]
	public async Task ReprocessBodyShouldTakeTheTableLockBeforeReadingTheUploadsAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		using var upload = await UploadAsync(client, Utf8WithBom(Csv(ScaleHeader, Scale(R1, "82"))));
		var token = TestContext.Current.CancellationToken;
		await using var holder = new NpgsqlConnection(connection);
		await holder.OpenAsync(token);
		await using var transaction = await holder.BeginTransactionAsync(token);
		await using (var lockCommand = new NpgsqlCommand("LOCK TABLE body_measurements IN SHARE ROW EXCLUSIVE MODE", holder, transaction))
		{
			await lockCommand.ExecuteNonQueryAsync(token);
		}

		// Act: a second file lands while the lock is held; a run that took the lock first reads it, one that read before waiting would miss it.
#pragma warning disable CA2025 // The run is awaited in the finally block below, before the client is disposed.
		var run = PostAsync(client, """{"scope":"body"}""");
#pragma warning restore CA2025
		HttpResponseMessage response;
		try
		{
			await Task.Delay(TimeSpan.FromSeconds(1), token);
			await InsertUploadAsync(connection, "tape", Csv(TapeHeader, Tape(R3, "38")), "late");
			await transaction.CommitAsync(token);
		}
		finally
		{
			response = await run;
		}

		using var disposable = response;

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await ReadAsync(response))["bodyMeasurementRows"]!.GetValue<int>().ShouldBe(2);
		upload.StatusCode.ShouldBe(HttpStatusCode.Created);
	}

	[Fact]
	public async Task ReprocessBodyShouldFailAndChangeNothingWhenAStoredFileNoLongerParsesAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		using var upload = await UploadAsync(client, Utf8WithBom(Csv(ScaleHeader, Scale(R1, "82"))));
		await InsertUploadAsync(connection, "scale", "not a csv", "broken");

		// Act
		using var response = await PostAsync(client, """{"scope":"body"}""");

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
		response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
		var problem = await ReadAsync(response);
		problem["type"]!.GetValue<string>().ShouldBe("urn:autonomics:problem:reprocess-integrity");
		problem["detail"]!.GetValue<string>().ShouldBe("Stored FitIndex upload 2 cannot be parsed.");
		(await ReadRowsAsync(connection)).Select(r => r.WeightKg).ShouldBe([82m]);
	}

	[Fact]
	public async Task TheSameStoredFilesShouldProjectTheSameRowsWhateverOrderTheyWereInsertedInAsync()
	{
		// Arrange: two exports with one uploaded_at, as the seeder writes them; B lacks R2 (deleted in FitIndex) and adds R4.
		var a = Csv(ScaleHeader, Scale(R3, "80", "20.0"), Scale(R2, "81", "21.0"), Scale(R1, "82", "22.0"));
		var b = Csv(ScaleHeader, Scale(R4, "79", "19.0"), Scale(R3, "80.5", "20.5"), Scale(R1, "82.5", "22.5"));
		var first = await postgres.CreateDatabaseAsync();
		var second = await postgres.CreateDatabaseAsync();
		await InsertUploadAsync(first, "scale", a, Sha(a));
		await InsertUploadAsync(first, "scale", b, Sha(b));
		await InsertUploadAsync(second, "scale", b, Sha(b));
		await InsertUploadAsync(second, "scale", a, Sha(a));

		// Act
		var firstRows = await ReprocessAndDescribeAsync(first, _time);
		var secondRows = await ReprocessAndDescribeAsync(second, _time);

		// Assert
		secondRows.ShouldBe(firstRows);
		firstRows.Count.ShouldBe(3);
		firstRows.ShouldAllBe(row => row.Contains(Sha(b), StringComparison.Ordinal));
	}

	[Fact]
	public async Task ReprocessBodyShouldBackfillTheSpanOfARowStoredWithoutOneAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		var csv = Csv(ScaleHeader, Scale(R3, "80"), Scale(R2, "81"), Scale(R1, "82"));
		await InsertUploadAsync(connection, "scale", csv, Sha(csv));

		// Act
		using var response = await PostAsync(client, """{"scope":"body"}""");

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await ReadSpansAsync(connection)).ShouldBe([(At(2026, 3, 1, 7, 10), At(2026, 3, 2, 7, 5))]);
		(await ReadRowsAsync(connection)).Count.ShouldBe(3);
	}

	[Fact]
	public async Task UploadShouldStoreTheSpanOfTheFileItselfAsync()
	{
		// Arrange: a stored file that does not parse and has no span makes the projection after the upload fail and roll back, so a span on the new row can only come from the upload.
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		await InsertUploadAsync(connection, "scale", "not a csv", "broken");
		var bytes = Utf8WithBom(Csv(ScaleHeader, Scale(R4, "79"), Scale(R1, "82"), Scale(R2, "81")));

		// Act / Assert: the in-process server rethrows what the controller does not map.
		await Should.ThrowAsync<Projections.ProjectionIntegrityException>(async () =>
		{
			using var response = await UploadAsync(client, bytes);
		});
		var spans = await ReadNullableSpansAsync(connection);
		spans.ShouldBe([(null, null), (At(2026, 3, 1, 7, 10), At(2026, 3, 3, 7, 15))]);
	}

	[Fact]
	public async Task ReprocessBodyShouldSkipAFileWhoseStoredSpanANewerFileCoversAsync()
	{
		// Arrange: the older file's stored span lies inside the newer export's, so its (broken) text is never read.
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		await InsertUploadAsync(connection, "scale", "not a csv", "covered", At(2026, 3, 1, 18, 30), At(2026, 3, 2, 7, 5));
		using var upload = await UploadAsync(client, Utf8WithBom(Csv(ScaleHeader, Scale(R4, "79"), Scale(R3, "80"), Scale(R2, "81"), Scale(R1, "82"))));

		// Act
		using var response = await PostAsync(client, """{"scope":"body"}""");

		// Assert
		upload.StatusCode.ShouldBe(HttpStatusCode.Created);
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await ReadAsync(response))["bodyMeasurementRows"]!.GetValue<int>().ShouldBe(4);
	}

	[Fact]
	public async Task ReprocessBodyShouldBackfillANewerFilesSpanBeforeDecidingWhichFilesToParseAsync()
	{
		// Arrange: the older file does not parse and is covered only by the newer file, whose span is still unknown.
		var connection = await postgres.CreateDatabaseAsync();
		await using var factory = new AutonomicsWebApplicationFactory(connection, _time);
		using var client = CreateClient(factory);
		await InsertUploadAsync(connection, "scale", "not a csv", "covered", At(2026, 3, 1, 7, 10), At(2026, 3, 2, 7, 5));
		var newer = Csv(ScaleHeader, Scale(R4, "79"), Scale(R3, "80"), Scale(R2, "81"), Scale(R1, "82"));
		await InsertUploadAsync(connection, "scale", newer, Sha(newer));

		// Act
		using var response = await PostAsync(client, """{"scope":"body"}""");

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await ReadAsync(response))["bodyMeasurementRows"]!.GetValue<int>().ShouldBe(4);
	}

	[Fact]
	public async Task UploadWithoutADatabaseShouldReturn503Async()
	{
		// Arrange
		await using var factory = AutonomicsWebApplicationFactory.WithoutDatabase();
		using var client = CreateClient(factory);

		// Act
		using var response = await UploadAsync(client, Utf8WithBom(Csv(ScaleHeader, Scale(R1, "82"))));

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
		response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
	}

	private static DateTime At(int year, int month, int day, int hour, int minute) => new(year, month, day, hour, minute, 0, DateTimeKind.Unspecified);

	private static byte[] Utf8WithBom(string text) => [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(text)];

	private static string Csv(string header, params string[] rows) => string.Join('\n', [header, .. rows]) + "\n";

	private static string Scale(string time, string weight, string bodyFat = "21.0") =>
		$"\"{time}\",{weight},24.5,{bodyFat},60.0,--,8,55.0,40.0,30.0,3.0,17.0,1700,35,--";

	private static string Tape(string time, string neck) => $"\"{time}\",{neck},--,100.0,85,--,95.5,31,31.5,55,55.5,36,36.5,0.85";

	// invalid-utf8: the bad bytes sit in the Remarks cell of an otherwise valid row, so only strict decoding can refuse the file.
	private static byte[] InvalidFile(string name) => name switch
	{
		"empty" => [],
		"invalid-utf8" => [.. Utf8WithBom(ScaleHeader + "\n\"03/01/2026, 07:10:00\",82,24.5,21.0,60.0,--,8,55.0,40.0,30.0,3.0,17.0,1700,35,"), 0xC3, 0x28, (byte)'\n'],
		"both-kinds" => Utf8WithBom(ScaleHeader + ",Neck(cm)\n"),
		"neither-kind" => Utf8WithBom("Time of Measurement,Height(cm)\n"),
		"missing-column" => Utf8WithBom(ScaleHeader.Replace(",BMI", string.Empty, StringComparison.Ordinal) + "\n"),
		"unknown-column" => Utf8WithBom(ScaleHeader + ",Mood\n"),
		"iso-timestamp" => Utf8WithBom(Csv(ScaleHeader, Scale("2026-03-02 07:10", "82"))),
		"wrong-cell-count" => Utf8WithBom(Csv(ScaleHeader, "\"03/01/2026, 07:10:00\",82,24.5")),
		"nul-in-remarks" => Utf8WithBom(ScaleHeader + "\n\"03/01/2026, 07:10:00\",82,24.5,21.0,60.0,--,8,55.0,40.0,30.0,3.0,17.0,1700,35,a\0b\n"),
		"abc" => Utf8WithBom(Csv(ScaleHeader, Scale(R1, "abc"))),
		_ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
	};

	private static HttpClient CreateClient(AutonomicsWebApplicationFactory factory) =>
		factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

	private static async Task<HttpResponseMessage> UploadAsync(HttpClient client, byte[] bytes, string fileName = InventedName)
	{
		using var content = new MultipartFormDataContent();
		using var file = new ByteArrayContent(bytes);
		file.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
		content.Add(file, "file", fileName);
		return await client.PostAsync(new Uri(UploadPath, UriKind.Relative), content, TestContext.Current.CancellationToken);
	}

	private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string body)
	{
		using var content = new StringContent(body, Encoding.UTF8, "application/json");
		return await client.PostAsync(new Uri(ReprocessPath, UriKind.Relative), content, TestContext.Current.CancellationToken);
	}

	private static async Task<JsonObject> ReadAsync(HttpResponseMessage response) =>
		(await response.Content.ReadFromJsonAsync<JsonObject>(TestContext.Current.CancellationToken))!;

	private static async Task SetEveryWeightToOneAsync(string connection)
	{
		await using var source = new NpgsqlConnection(connection);
		await source.OpenAsync(TestContext.Current.CancellationToken);
		await using var command = new NpgsqlCommand("UPDATE body_measurements SET weight_kg = 1", source);
		await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
	}

	private static async Task DeleteTheSecondDayAsync(string connection)
	{
		await using var source = new NpgsqlConnection(connection);
		await source.OpenAsync(TestContext.Current.CancellationToken);
		await using var command = new NpgsqlCommand("DELETE FROM body_measurements WHERE date = '2026-03-02'", source);
		await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
	}

	private static async Task InsertUploadAsync(string connection, string kind, string csv, string sha, DateTime? first = null, DateTime? last = null)
	{
		var token = TestContext.Current.CancellationToken;
		await using var source = new NpgsqlConnection(connection);
		await source.OpenAsync(token);
		await using var command = new NpgsqlCommand(
			"INSERT INTO fitindex_uploads (kind, filename, raw_csv, sha256, uploaded_at, first_reading_local, last_reading_local) VALUES (@kind, 'x.csv', @csv, @sha, @at, @first, @last)",
			source);
		command.Parameters.AddWithValue("kind", kind);
		command.Parameters.AddWithValue("csv", csv);
		command.Parameters.AddWithValue("sha", sha);
		command.Parameters.AddWithValue("at", new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero));
		command.Parameters.Add(new NpgsqlParameter<DateTime?>("first", first) { NpgsqlDbType = NpgsqlTypes.NpgsqlDbType.Timestamp });
		command.Parameters.Add(new NpgsqlParameter<DateTime?>("last", last) { NpgsqlDbType = NpgsqlTypes.NpgsqlDbType.Timestamp });
		await command.ExecuteNonQueryAsync(token);
	}

	private static string Sha(string csv) => Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(csv)));

	// Every projected row as text with the columns that depend on insertion order (projected_at, upload_id) replaced by the sha256 of its upload.
	private static async Task<List<string>> ReprocessAndDescribeAsync(string connection, FakeTimeProvider time)
	{
		var token = TestContext.Current.CancellationToken;
		await using var factory = new AutonomicsWebApplicationFactory(connection, time);
		using var client = CreateClient(factory);
		using var response = await PostAsync(client, """{"scope":"body"}""");
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		await using var source = new NpgsqlConnection(connection);
		await source.OpenAsync(token);
		await using var command = new NpgsqlCommand(
			"SELECT ((to_jsonb(b) - 'projected_at' - 'upload_id') || jsonb_build_object('sha256', u.sha256))::text FROM body_measurements b JOIN fitindex_uploads u ON u.id = b.upload_id ORDER BY b.kind, b.measured_local, b.seq",
			source);
		await using var reader = await command.ExecuteReaderAsync(token);
		var rows = new List<string>();
		while (await reader.ReadAsync(token))
		{
			rows.Add(await reader.GetFieldValueAsync<string>(0, token));
		}

		return rows;
	}

	private static async Task<List<(DateTime First, DateTime Last)>> ReadSpansAsync(string connection) =>
		[.. (await ReadNullableSpansAsync(connection)).Select(span => (span.First!.Value, span.Last!.Value))];

	private static async Task<List<(DateTime? First, DateTime? Last)>> ReadNullableSpansAsync(string connection)
	{
		var token = TestContext.Current.CancellationToken;
		await using var source = new NpgsqlConnection(connection);
		await source.OpenAsync(token);
		await using var command = new NpgsqlCommand("SELECT first_reading_local, last_reading_local FROM fitindex_uploads ORDER BY id", source);
		await using var reader = await command.ExecuteReaderAsync(token);
		var spans = new List<(DateTime?, DateTime?)>();
		while (await reader.ReadAsync(token))
		{
			spans.Add((await reader.GetFieldValueAsync<DateTime?>(0, token), await reader.GetFieldValueAsync<DateTime?>(1, token)));
		}

		return spans;
	}

	private static async Task<string> HashRowsAsync(string connection)
	{
		await using var source = new NpgsqlConnection(connection);
		await source.OpenAsync(TestContext.Current.CancellationToken);
		await using var command = new NpgsqlCommand("SELECT md5(string_agg((to_jsonb(b) - 'projected_at')::text, ',' ORDER BY kind, measured_local, seq)) FROM body_measurements b", source);
		return (string)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
	}

	private static async Task<List<UploadRow>> ReadUploadsAsync(string connection)
	{
		await using var source = new NpgsqlConnection(connection);
		await source.OpenAsync(TestContext.Current.CancellationToken);
		await using var command = new NpgsqlCommand("SELECT id, kind, filename, raw_csv, sha256, uploaded_at FROM fitindex_uploads ORDER BY id", source);
		await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
		var token = TestContext.Current.CancellationToken;
		var rows = new List<UploadRow>();
		while (await reader.ReadAsync(token))
		{
			rows.Add(new UploadRow(
				await reader.GetFieldValueAsync<long>(0, token),
				await reader.GetFieldValueAsync<string>(1, token),
				await reader.GetFieldValueAsync<string>(2, token),
				await reader.GetFieldValueAsync<string>(3, token),
				await reader.GetFieldValueAsync<string>(4, token),
				await reader.GetFieldValueAsync<DateTimeOffset>(5, token)));
		}

		return rows;
	}

	private static async Task<List<BodyRow>> ReadRowsAsync(string connection)
	{
		await using var source = new NpgsqlConnection(connection);
		await source.OpenAsync(TestContext.Current.CancellationToken);
		await using var command = new NpgsqlCommand(
			"SELECT kind, measured_local, seq, date, upload_id, weight_kg, body_fat_percent, neck_cm, waist_hip_ratio, projector_version, projected_at FROM body_measurements ORDER BY kind, measured_local, seq",
			source);
		await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
		var token = TestContext.Current.CancellationToken;
		var rows = new List<BodyRow>();
		while (await reader.ReadAsync(token))
		{
			rows.Add(new BodyRow(
				await reader.GetFieldValueAsync<string>(0, token),
				await reader.GetFieldValueAsync<DateTime>(1, token),
				await reader.GetFieldValueAsync<int>(2, token),
				await reader.GetFieldValueAsync<DateOnly>(3, token),
				await reader.GetFieldValueAsync<long>(4, token),
				await reader.GetFieldValueAsync<decimal?>(5, token),
				await reader.GetFieldValueAsync<decimal?>(6, token),
				await reader.GetFieldValueAsync<decimal?>(7, token),
				await reader.GetFieldValueAsync<decimal?>(8, token),
				await reader.GetFieldValueAsync<int>(9, token),
				await reader.GetFieldValueAsync<DateTimeOffset>(10, token)));
		}

		return rows;
	}

	private sealed record UploadRow(long Id, string Kind, string Filename, string RawCsv, string Sha256, DateTimeOffset UploadedAt);

	private sealed record BodyRow(
		string Kind,
		DateTime MeasuredLocal,
		int Seq,
		DateOnly Date,
		long UploadId,
		decimal? WeightKg,
		decimal? BodyFatPercent,
		decimal? NeckCm,
		decimal? WaistHipRatio,
		int ProjectorVersion,
		DateTimeOffset ProjectedAt);
}
