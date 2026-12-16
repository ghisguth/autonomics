using System.Net;
using System.Text.Json.Nodes;

using Autonomics.Models;
using Autonomics.Sync;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

/// <summary><c>POST /api/sync/garmin</c>: the "Sync now" button's route, mapping what the sync service decided.</summary>
public sealed class SyncNowComponentTests
{
	private const string Path = "/autonomics/api/sync/garmin";
	private const string BackfillPath = "/autonomics/api/sync/garmin/backfill";
	private const string BackfillBody = """{"from":"2026-01-01"}""";

	[Fact]
	public async Task StartedShouldBe202WithTheRunningRunAsync()
	{
		// Arrange
		var running = RecordingSyncService.Run(SyncRunStatus.Running);
		var sync = new RecordingSyncService { Result = () => new SyncStarted(running, Task.FromResult(RecordingSyncService.Run(SyncRunStatus.Succeeded))) };
		await using var host = new SyncNowHost(sync);
		using var client = host.CreateClient();

		// Act
		using var content = new StringContent(string.Empty, System.Text.Encoding.UTF8, "application/json");
		using var response = await client.PostAsync(new Uri(Path, UriKind.Relative), content, TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
		var json = await ReadAsync(response);
		json["id"]!.GetValue<long>().ShouldBe(running.Id);
		json["status"]!.GetValue<string>().ShouldBe("running");
		json["trigger"]!.GetValue<string>().ShouldBe("manual");
		sync.Triggers.ShouldBe([SyncTrigger.Manual]);
	}

	[Fact]
	public async Task AlreadyRunningShouldBe409WithTheRunningRunAsync()
	{
		// Arrange
		var sync = new RecordingSyncService { Result = () => new SyncAlreadyRunning(RecordingSyncService.Run(SyncRunStatus.Running, SyncTrigger.Schedule)) };
		await using var host = new SyncNowHost(sync);
		using var client = host.CreateClient();

		// Act
		using var content = new StringContent(string.Empty, System.Text.Encoding.UTF8, "application/json");
		using var response = await client.PostAsync(new Uri(Path, UriKind.Relative), content, TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
		response.Content.Headers.ContentType!.MediaType.ShouldBe("application/json");
		var json = await ReadAsync(response);
		json["status"]!.GetValue<string>().ShouldBe("running");
		json["trigger"]!.GetValue<string>().ShouldBe("schedule");
		json.ContainsKey("type").ShouldBeFalse();
	}

	[Fact]
	public async Task SkippedShouldBe202WithTheSkippedRunAsync()
	{
		// Arrange
		var sync = new RecordingSyncService { Result = () => new SyncSkipped(RecordingSyncService.Run(SyncRunStatus.Skipped, error: "CoolingDown")) };
		await using var host = new SyncNowHost(sync);
		using var client = host.CreateClient();

		// Act
		using var content = new StringContent(string.Empty, System.Text.Encoding.UTF8, "application/json");
		using var response = await client.PostAsync(new Uri(Path, UriKind.Relative), content, TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
		var json = await ReadAsync(response);
		json["status"]!.GetValue<string>().ShouldBe("skipped");
		json["error"]!.GetValue<string>().ShouldBe("CoolingDown");
	}

	[Fact]
	public async Task BackfillStartedShouldBe202WithTheRunningRunAsync()
	{
		// Arrange
		var running = RecordingSyncService.Run(SyncRunStatus.Running, SyncTrigger.Backfill);
		var sync = new RecordingSyncService { Result = () => new SyncStarted(running, Task.FromResult(RecordingSyncService.Run(SyncRunStatus.Succeeded, SyncTrigger.Backfill))) };
		await using var host = new SyncNowHost(sync);
		using var client = host.CreateClient();

		// Act
		using var content = new StringContent(BackfillBody, System.Text.Encoding.UTF8, "application/json");
		using var response = await client.PostAsync(new Uri(BackfillPath, UriKind.Relative), content, TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
		var json = await ReadAsync(response);
		json["id"]!.GetValue<long>().ShouldBe(running.Id);
		json["trigger"]!.GetValue<string>().ShouldBe("backfill");
		sync.Triggers.ShouldBe([SyncTrigger.Backfill]);
		sync.BackfillFroms.ShouldBe([new DateOnly(2026, 1, 1)]);
	}

	[Fact]
	public async Task BackfillAlreadyRunningShouldBe409Async()
	{
		// Arrange
		var sync = new RecordingSyncService { Result = () => new SyncAlreadyRunning(RecordingSyncService.Run(SyncRunStatus.Running, SyncTrigger.Schedule)) };
		await using var host = new SyncNowHost(sync);
		using var client = host.CreateClient();

		// Act
		using var content = new StringContent(BackfillBody, System.Text.Encoding.UTF8, "application/json");
		using var response = await client.PostAsync(new Uri(BackfillPath, UriKind.Relative), content, TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
		var json = await ReadAsync(response);
		json["status"]!.GetValue<string>().ShouldBe("running");
	}

	// passes-at-base: the backfill route already maps a skipped run to 202 (docs/architecture/API.md documents it); the test pins it
	[Fact]
	public async Task BackfillSkippedShouldBe202WithTheSkippedRunAsync()
	{
		// Arrange
		var sync = new RecordingSyncService { Result = () => new SyncSkipped(RecordingSyncService.Run(SyncRunStatus.Skipped, SyncTrigger.Backfill, error: "CoolingDown")) };
		await using var host = new SyncNowHost(sync);
		using var client = host.CreateClient();

		// Act
		using var content = new StringContent(BackfillBody, System.Text.Encoding.UTF8, "application/json");
		using var response = await client.PostAsync(new Uri(BackfillPath, UriKind.Relative), content, TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
		var json = await ReadAsync(response);
		json["status"]!.GetValue<string>().ShouldBe("skipped");
		json["trigger"]!.GetValue<string>().ShouldBe("backfill");
		json["error"]!.GetValue<string>().ShouldBe("CoolingDown");
	}

	[Fact]
	public async Task BackfillRefusedShouldBe400WithTheReasonAsync()
	{
		// Arrange
		var sync = new RecordingSyncService { Result = () => new SyncBackfillRefused("Nothing older to fetch: the history already reaches 2026-10-20.") };
		await using var host = new SyncNowHost(sync);
		using var client = host.CreateClient();

		// Act
		using var content = new StringContent(BackfillBody, System.Text.Encoding.UTF8, "application/json");
		using var response = await client.PostAsync(new Uri(BackfillPath, UriKind.Relative), content, TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
		var json = await ReadAsync(response);
		json["title"]!.GetValue<string>().ShouldBe("Nothing older to fetch: the history already reaches 2026-10-20.");
	}

	[Fact]
	public async Task BackfillWithoutFromShouldBe400Async()
	{
		// Arrange
		var sync = new RecordingSyncService();
		await using var host = new SyncNowHost(sync);
		using var client = host.CreateClient();

		// Act
		using var content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");
		using var response = await client.PostAsync(new Uri(BackfillPath, UriKind.Relative), content, TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
		sync.Triggers.ShouldBeEmpty();
	}

	[Fact]
	public async Task WithoutDatabaseShouldBe503Async()
	{
		// Arrange
		await using var factory = AutonomicsWebApplicationFactory.WithoutDatabase();
		using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

		// Act
		using var content = new StringContent(string.Empty, System.Text.Encoding.UTF8, "application/json");
		using var response = await client.PostAsync(new Uri(Path, UriKind.Relative), content, TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
	}

	private static async Task<JsonObject> ReadAsync(HttpResponseMessage response)
	{
		var json = await response.Content.ReadFromJsonAsync<JsonObject>(TestContext.Current.CancellationToken);
		json.ShouldNotBeNull();
		return json;
	}

	private sealed class SyncNowHost : IAsyncDisposable
	{
		private readonly AutonomicsWebApplicationFactory _parent = new();
		private readonly WebApplicationFactory<Program> _child;

		public SyncNowHost(RecordingSyncService sync)
		{
			_child = _parent.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
			{
				services.RemoveAll<ISyncService>();
				services.AddSingleton<ISyncService>(sync);
			}));
		}

		public HttpClient CreateClient() => _child.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

		public async ValueTask DisposeAsync()
		{
			await _child.DisposeAsync();
			await _parent.DisposeAsync();
		}
	}
}
