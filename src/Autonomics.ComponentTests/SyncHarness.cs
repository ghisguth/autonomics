using System.Globalization;
using System.Text.Json.Nodes;

using Autonomics.Garmin.Auth;
using Autonomics.Garmin.Connect;
using Autonomics.Models;
using Autonomics.Storage;
using Autonomics.Sync;
using Autonomics.Testing;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

using Npgsql;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

/// <summary>The app over a real Postgres database with the Garmin client and session replaced by scripted fakes, a fake clock at 2026-12-09 02:00 Los Angeles time, and every log line captured.</summary>
internal sealed class SyncHarness : IAsyncDisposable
{
	private readonly AutonomicsWebApplicationFactory _inner;
	private readonly WebApplicationFactory<Program> _factory;
	private readonly NpgsqlDataSource _data;

	private SyncHarness(AutonomicsWebApplicationFactory inner, WebApplicationFactory<Program> factory, NpgsqlDataSource data, FakeTimeProvider time, FakeGarminConnectClient garmin, FakeGarminSession session, ListLoggerProvider logs)
	{
		_inner = inner;
		_factory = factory;
		_data = data;
		Time = time;
		Garmin = garmin;
		Session = session;
		Logs = logs;
	}

	public FakeTimeProvider Time { get; }

	public FakeGarminConnectClient Garmin { get; }

	public FakeGarminSession Session { get; }

	public ListLoggerProvider Logs { get; }

	public IServiceProvider Services => _factory.Services;

	public ISyncService Sync => Services.GetRequiredService<ISyncService>();

	/// <summary>Creates the harness; the main database holds the 2026-12-06 archive day (66 steps) unless <paramref name="seedArchiveDay"/> is false. With <paramref name="mock"/> the app runs in Development with <c>Sync:Source = mock</c>; <paramref name="timeZone"/> overrides <c>Calendar:TimeZone</c> when given.</summary>
	public static async Task<SyncHarness> CreateAsync(PostgresFixture postgres, string requestDelay = "00:00:00", Action<IServiceCollection>? configure = null, bool seedArchiveDay = true, bool mock = false, string? timeZone = null, string backfillPause = "00:00:00")
	{
		ArgumentNullException.ThrowIfNull(postgres);
		var connection = await postgres.CreateDatabaseAsync();
		var blobConnection = await postgres.CreateBlobDatabaseAsync();
		var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));
		var garmin = new FakeGarminConnectClient();
		var session = new FakeGarminSession();
		var logs = new ListLoggerProvider();
		var inner = new AutonomicsWebApplicationFactory(connection, time, blobConnection);
		var factory = inner.WithWebHostBuilder(builder =>
		{
			builder.UseSetting("Sync:RequestDelay", requestDelay);
			builder.UseSetting("Sync:BackfillPause", backfillPause);
			if (timeZone is not null)
			{
				builder.UseSetting("Calendar:TimeZone", timeZone);
			}

			if (mock)
			{
				builder.UseEnvironment("Development");
				builder.UseSetting("Sync:Source", "mock");
			}

			builder.UseSetting("Logging:LogLevel:Autonomics.Sync", "Information");
			builder.ConfigureTestServices(services =>
			{
				services.RemoveAll<IGarminConnectClient>();
				services.AddSingleton<IGarminConnectClient>(garmin);
				services.RemoveAll<IGarminSession>();
				services.AddSingleton<IGarminSession>(session);
				services.AddSingleton<ILoggerProvider>(logs);
				configure?.Invoke(services);
			});
		});
		var harness = new SyncHarness(inner, factory, NpgsqlDataSource.Create(connection), time, garmin, session, logs);
		if (seedArchiveDay)
		{
			await harness.ExecuteAsync("INSERT INTO garmin_daily_raw VALUES ('2026-12-06', 'steps', '[{\"steps\": 66}]', '2026-12-07T00:00:00Z', 'archive'), ('2026-12-06', 'stats_and_body', '{\"totalSteps\": 66}', '2026-12-07T00:00:00Z', 'archive')");
		}

		return harness;
	}

	/// <summary>Builds the Garmin summary of an activity from the strength sample, with another id, start and name.</summary>
	/// <param name="id">The activity id.</param>
	/// <param name="startTimeLocal">The local start, <c>yyyy-MM-dd HH:mm:ss</c>.</param>
	/// <param name="name">The activity name, or null for the sample's.</param>
	/// <returns>The list element.</returns>
	public static GarminActivityMeta Meta(long id, string startTimeLocal, string? name = null)
	{
		var node = JsonNode.Parse(GarminSamples.Text("90000000011_meta.json"))!.AsObject();
		node["activityId"] = id;
		node["startTimeLocal"] = startTimeLocal;
		if (name is not null)
		{
			node["activityName"] = name;
		}

		return new GarminActivityMeta(id, node.ToJsonString());
	}

	/// <summary>Creates an in-process client of the app under test, for a route that needs the real sync behind it.</summary>
	public HttpClient CreateClient() => _factory.CreateClient();

	/// <summary>Starts a run and waits for its completion.</summary>
	/// <param name="trigger">What starts the run.</param>
	/// <returns>The finished row.</returns>
	public async Task<SyncRunDto> RunAsync(SyncTrigger trigger = SyncTrigger.Manual)
	{
		var start = await Sync.StartAsync(trigger, TestContext.Current.CancellationToken);
		var started = start.ShouldBeOfType<SyncStarted>();
		return await started.Completion.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);
	}

	public async Task ExecuteAsync(string sql)
	{
		await using var command = _data.CreateCommand(sql);
		await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
	}

	public async Task<object[]> ReadAsync(string sql)
	{
		var rows = await ReadAllAsync(sql);
		return rows.Count > 0 ? rows[0] : throw new InvalidOperationException("The query returned no row: " + sql);
	}

	public async Task<List<object[]>> ReadAllAsync(string sql)
	{
		await using var command = _data.CreateCommand(sql);
		await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
		var rows = new List<object[]>();
		while (await reader.ReadAsync(TestContext.Current.CancellationToken))
		{
			var values = new object[reader.FieldCount];
			reader.GetValues(values);
			rows.Add(values);
		}

		return rows;
	}

	public async Task<long> CountAsync(string sql) => (long)(await ReadAsync(sql))[0];

	public async Task<JsonNode> CountsOfAsync(long runId) => JsonNode.Parse((string)(await ReadAsync(string.Create(CultureInfo.InvariantCulture, $"SELECT counts::text FROM sync_runs WHERE id = {runId}")))[0])!;

	/// <summary>Stores a sample activity as the seeder would: the raw row, and its zip in the blob database.</summary>
	/// <param name="id">The sample activity id (90000000010 or 90000000011).</param>
	public async Task SeedKnownActivityAsync(long id)
	{
		var token = TestContext.Current.CancellationToken;
		var zip = await File.ReadAllBytesAsync(GarminSamples.Path($"{id}.zip"), token);
		var sha = await Services.GetRequiredService<IActivityFitBlobStore>().AddAsync(id, zip, token);
		var meta = await File.ReadAllTextAsync(GarminSamples.Path($"{id}_meta.json"), token);
		var start = DateTime.Parse(JsonNode.Parse(meta)!["startTimeLocal"]!.GetValue<string>(), CultureInfo.InvariantCulture);
		await using var command = _data.CreateCommand("INSERT INTO garmin_activity_raw (activity_id, meta, fit_sha256, start_time_local, fetched_at, source) VALUES (@id, @meta::jsonb, @sha, @start, '2026-12-08T00:00:00Z', 'archive')");
		command.Parameters.AddWithValue("id", id);
		command.Parameters.AddWithValue("meta", meta);
		command.Parameters.AddWithValue("sha", sha);
		command.Parameters.AddWithValue("start", start);
		await command.ExecuteNonQueryAsync(token);
	}

	/// <summary>Stores a sample activity as a fileless row: the raw row with a null hash and no blob, the state a file-less activity leaves (docs/architecture/GARMIN.md section 4).</summary>
	/// <param name="id">The sample activity id (90000000010 or 90000000011).</param>
	public async Task SeedFilelessKnownActivityAsync(long id)
	{
		var token = TestContext.Current.CancellationToken;
		var meta = await File.ReadAllTextAsync(GarminSamples.Path($"{id}_meta.json"), token);
		var start = DateTime.Parse(JsonNode.Parse(meta)!["startTimeLocal"]!.GetValue<string>(), CultureInfo.InvariantCulture);
		await using var command = _data.CreateCommand("INSERT INTO garmin_activity_raw (activity_id, meta, fit_sha256, start_time_local, fetched_at, source) VALUES (@id, @meta::jsonb, NULL, @start, '2026-12-08T00:00:00Z', 'archive')");
		command.Parameters.AddWithValue("id", id);
		command.Parameters.AddWithValue("meta", meta);
		command.Parameters.AddWithValue("start", start);
		await command.ExecuteNonQueryAsync(token);
	}

	public async ValueTask DisposeAsync()
	{
		await _factory.DisposeAsync();
		await _inner.DisposeAsync();
		await _data.DisposeAsync();
	}
}
