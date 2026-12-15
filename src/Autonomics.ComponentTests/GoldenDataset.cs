using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;

using Autonomics.Testing;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Time.Testing;

using Npgsql;

using Shouldly;

using Xunit;

using static Autonomics.ComponentTests.RawSeed;

namespace Autonomics.ComponentTests;

/// <summary>
/// The one made-up dataset every API golden snapshot reads, built only from raw input: the committed sample day, generated raw days, raw activities, FitIndex uploads and one HR zone
/// profile, then <c>POST /api/reprocess</c>. The day tags are user input like the profile, so they are inserted directly and a reprocess never touches them. Nothing here is real data; every
/// value is a fixed formula of the day index (no randomness).
/// </summary>
public sealed class GoldenDataset(PostgresFixture postgres) : IAsyncLifetime
{
	/// <summary>The first day of the snapshot range.</summary>
	public const string From = "2026-11-16";

	/// <summary>The last day of the snapshot range, and the sample day.</summary>
	public const string To = "2026-12-06";

	private static readonly DateOnly SampleDay = new(2026, 12, 6);
	private static readonly DateOnly FirstGeneratedDay = new(2026, 9, 21);
	private static readonly DateOnly LastGeneratedDay = new(2026, 12, 5);
	private static readonly DateOnly MissingDay = new(2026, 11, 26);
	private static readonly DateOnly FirstDip = new(2026, 11, 28);
	private static readonly DateOnly LastDip = new(2026, 11, 30);
	private static readonly DateOnly FirstSleepGap = new(2026, 12, 1);
	private static readonly DateOnly LastSleepGap = new(2026, 12, 3);

	private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero));

	private AutonomicsWebApplicationFactory? _factory;

	/// <summary>Gets a client over the seeded app.</summary>
	public HttpClient Client { get; private set; } = null!;

	/// <summary>Gets the app, for the endpoint inventory.</summary>
	public AutonomicsWebApplicationFactory Factory => _factory ?? throw new InvalidOperationException("The dataset is not initialized.");

	/// <inheritdoc />
	public async ValueTask InitializeAsync()
	{
		var token = TestContext.Current.CancellationToken;
		var main = await postgres.CreateDatabaseAsync();
		var blobs = await postgres.CreateBlobDatabaseAsync();
		_factory = new AutonomicsWebApplicationFactory(main, _time, blobs);
		Client = _factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

		await SeedSampleDayAsync(main);
		await SeedGeneratedDaysAsync(main);
		await SeedActivitiesAsync(main, _factory);
		await UploadAsync(Client, Utf8WithBom(string.Join('\n', [ScaleHeader, Scale("12/01/2026, 07:10:00", "82.4"), Scale("12/05/2026, 07:05:00", "81.9")]) + "\n"));
		await UploadAsync(Client, Utf8WithBom(string.Join('\n', [TapeHeader, Tape("12/01/2026, 07:10:00", "38.5")]) + "\n"));
		await ExecuteAsync(
			main,
			"INSERT INTO hr_zone_profiles (valid_from, max_hr_bpm, resting_hr_bpm, z1_floor, z2_floor, z3_floor, z4_floor, z5_floor, method) VALUES ('2026-01-01', 190, 50, 95, 114, 133, 152, 171, 'percent_max')");
		await ExecuteAsync(main, "INSERT INTO day_tags (date, tag) VALUES ('2026-11-28', 'illness'), ('2026-11-29', 'illness'), ('2026-11-29', 'travel')");

		using var content = new StringContent("{}", Encoding.UTF8, "application/json");
		using var response = await Client.PostAsync(new Uri("/autonomics/api/reprocess", UriKind.Relative), content, token);
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
	}

	/// <inheritdoc />
	public async ValueTask DisposeAsync()
	{
		Client?.Dispose();
		if (_factory is not null)
		{
			await _factory.DisposeAsync();
		}
	}

	private static async Task SeedSampleDayAsync(string main)
	{
		foreach (var directory in Directory.EnumerateDirectories(GarminSamples.Path("metrics")).Order(StringComparer.Ordinal))
		{
			var file = Path.Combine(directory, "2026-12-06.json");
			if (File.Exists(file))
			{
				await UpsertRawAsync(main, SampleDay, Path.GetFileName(directory), await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken));
			}
		}
	}

	private static async Task SeedGeneratedDaysAsync(string main)
	{
		for (var date = FirstGeneratedDay; date <= LastGeneratedDay; date = date.AddDays(1))
		{
			if (date == MissingDay)
			{
				continue;
			}

			var i = date.DayNumber - FirstGeneratedDay.DayNumber;
			var dip = date >= FirstDip && date <= LastDip;
			var hrv = dip ? 30 : 60 + (i * 7 % 5) - 2;
			var status = dip ? "LOW" : "BALANCED";
			var vo2 = 48.0 + (Math.Min(i, 30) * 0.1);
			await UpsertRawAsync(main, date, "rhr_day", Object("allMetrics", Object("metricsMap", Object("WELLNESS_RESTING_HEART_RATE", new JsonArray(Object("value", 52 + (i * 3 % 5)))))).ToJsonString());
			await UpsertRawAsync(
				main,
				date,
				"hrv",
				new JsonObject { ["hrvSummary"] = new JsonObject { ["weeklyAvg"] = hrv, ["lastNightAvg"] = hrv, ["status"] = status, ["baseline"] = new JsonObject { ["lowUpper"] = 50, ["balancedLow"] = 54, ["balancedUpper"] = 68 } } }.ToJsonString());
			await UpsertRawAsync(
				main,
				date,
				"stats_and_body",
				new JsonObject { ["totalSteps"] = 8000 + (i * 37 % 3000), ["maxHeartRate"] = 150 + (i % 20), ["vigorousIntensityMinutes"] = i % 30, ["activeKilocalories"] = 400 + (i * 13 % 300), ["bmrKilocalories"] = 1700 }.ToJsonString());
			await UpsertRawAsync(main, date, "max_metrics", new JsonArray(Object("generic", Object("vo2MaxPreciseValue", vo2))).ToJsonString());
			if (date < FirstSleepGap || date > LastSleepGap)
			{
				await UpsertRawAsync(main, date, "sleep", Object("dailySleepDTO", new JsonObject { ["sleepTimeSeconds"] = 25200 + (i % 4 * 900), ["sleepScores"] = Object("overall", Object("value", 78 + (i % 6))) }).ToJsonString());
				await UpsertRawAsync(
					main,
					date,
					"training_readiness",
					new JsonArray(new JsonObject { ["timestamp"] = $"{date:yyyy-MM-dd}T06:00:00.0", ["score"] = 65 + (i * 5 % 11), ["recoveryTime"] = 600 + (i * 10) }).ToJsonString());
			}
		}
	}

	private static async Task SeedActivitiesAsync(string main, AutonomicsWebApplicationFactory factory)
	{
		foreach (var id in new[] { 90000000010L, 90000000011L })
		{
			await SeedActivityAsync(main, factory, id);
		}

		// Seven runs of one kind, getting faster and cheaper in heart rate: three windows of two with deltas (the sample run joins them).
		var runDays = new[] { "2026-11-17", "2026-11-20", "2026-11-24", "2026-11-27", "2026-12-01", "2026-12-03" };
		for (var k = 0; k < runDays.Length; k++)
		{
			var speed = 2.9m + (k * 0.05m);
			var meta = $$"""
				{"activityId":{{90000000101 + k}},"activityName":"Morning run","startTimeLocal":"{{runDays[k]}} 07:30:00","activityType":{"typeKey":"running","parentTypeId":17},
				"distance":{{9000 + (k * 100)}}.0,"duration":{{3000 - (k * 40)}}.0,"movingDuration":{{2980 - (k * 40)}}.0,"elevationGain":{{40 + k}}.0,"averageSpeed":{{speed.ToString(CultureInfo.InvariantCulture)}},
				"averageHR":{{146 - k}}.0,"maxHR":{{165 - k}}.0,"avgRespirationRate":{{28 - k}}.0,"activityTrainingLoad":{{120 + (k * 3)}}.0}
				""";
			await InsertActivityAsync(main, 90000000101 + k, runDays[k] + " 07:30:00", meta);
		}

		// Four sessions of one routine: the leg press repeats, and the third lift is a typing slip of 160 kg among 100 to 105.
		var weights = new[] { 100000, 102500, 160000, 105000 };
		var strengthDays = new[] { "2026-11-18", "2026-11-25", "2026-12-02", "2026-12-05" };
		for (var k = 0; k < strengthDays.Length; k++)
		{
			var meta = $$"""
				{"activityId":{{90000000111 + k}},"activityName":"Lower body","startTimeLocal":"{{strengthDays[k]}} 18:00:00","activityType":{"typeKey":"strength_training","parentTypeId":29},
				"distance":0.0,"duration":2400.0,"movingDuration":2100.0,"averageHR":112.0,"maxHR":141.0,"anaerobicTrainingEffect":1.{{k}},"activityTrainingLoad":{{40 + k}}.0,
				"summarizedExerciseSets":[{"category":"SQUAT","subCategory":"LEG_PRESS","reps":30,"sets":3,"volume":{{weights[k] * 30}},"maxWeight":{{weights[k]}}},
				{"category":"LEG_CURL","subCategory":"WEIGHTED_LEG_CURL","reps":24,"sets":3,"volume":{{30000 * 24}},"maxWeight":30000}]}
				""";
			await InsertActivityAsync(main, 90000000111 + k, strengthDays[k] + " 18:00:00", meta);
		}
	}

	private static async Task InsertActivityAsync(string main, long id, string startLocal, string meta)
	{
		await using var source = new NpgsqlConnection(main);
		await source.OpenAsync(TestContext.Current.CancellationToken);
		await using var command = new NpgsqlCommand(
			"INSERT INTO garmin_activity_raw (activity_id, meta, fit_sha256, start_time_local, fetched_at, source) VALUES (@id, @meta::jsonb, NULL, @start, @fetched, 'archive')",
			source);
		command.Parameters.AddWithValue("id", id);
		command.Parameters.AddWithValue("meta", meta);
		command.Parameters.AddWithValue("start", DateTime.Parse(startLocal, CultureInfo.InvariantCulture));
		command.Parameters.AddWithValue("fetched", new DateTimeOffset(2026, 12, 9, 9, 0, 0, TimeSpan.Zero));
		await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
	}

	private static JsonObject Object(string name, JsonNode? value) => new() { [name] = value };

	private static async Task ExecuteAsync(string connection, string sql)
	{
		await using var source = NpgsqlDataSource.Create(connection);
		await using var command = source.CreateCommand(sql);
		await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
	}
}
