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
