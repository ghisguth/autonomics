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

/// <summary><c>POST /api/internal/sync/garmin</c>: the CronJob route starts the real sync and answers at once.</summary>
public sealed class InternalSyncComponentTests
{
	private const string Path = "/autonomics/api/internal/sync/garmin";
	private const string TokenHeader = "X-Autonomics-Token";

	[Theory]
	[InlineData("started")]
	[InlineData("alreadyRunning")]
	[InlineData("skipped")]
	public async Task EveryOutcomeShouldBe202WithTheRunAndOneScheduleStartAsync(string outcome)
	{
		// Arrange
		var running = RecordingSyncService.Run(SyncRunStatus.Running, SyncTrigger.Schedule);
		var skipped = RecordingSyncService.Run(SyncRunStatus.Skipped, SyncTrigger.Schedule, "CoolingDown");
		SyncStart result = outcome switch
		{
			"started" => new SyncStarted(running, Task.FromResult(RecordingSyncService.Run(SyncRunStatus.Succeeded, SyncTrigger.Schedule))),
			"alreadyRunning" => new SyncAlreadyRunning(running),
			_ => new SyncSkipped(skipped),
		};
		var expected = outcome == "skipped" ? "skipped" : "running";
		var sync = new RecordingSyncService { Result = () => result };
		await using var host = new InternalSyncHost(sync);
		using var client = host.CreateClient();
		using var request = Post(AutonomicsWebApplicationFactory.ApiToken);

		// Act
		using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
		var json = await response.Content.ReadFromJsonAsync<JsonObject>(TestContext.Current.CancellationToken);
		json.ShouldNotBeNull();
		json["id"]!.GetValue<long>().ShouldBe(41);
		json["status"]!.GetValue<string>().ShouldBe(expected);
		json["trigger"]!.GetValue<string>().ShouldBe("schedule");
		sync.Triggers.ShouldBe([SyncTrigger.Schedule]);
	}

	[Fact]
	public async Task StartedShouldAnswerBeforeTheRunCompletesAsync()
	{
		// Arrange
		var pending = new TaskCompletionSource<SyncRunDto>();
		var sync = new RecordingSyncService { Result = () => new SyncStarted(RecordingSyncService.Run(SyncRunStatus.Running, SyncTrigger.Schedule), pending.Task) };
		await using var host = new InternalSyncHost(sync);
		using var client = host.CreateClient();
		using var request = Post(AutonomicsWebApplicationFactory.ApiToken);

		// Act
		using var response = await client.SendAsync(request, TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
		pending.Task.IsCompleted.ShouldBeFalse();
	}

	[Theory]
	[InlineData(null, null)]
	[InlineData("wrong-token", null)]
	[InlineData("", "")]
	public async Task AnUnauthorizedCallShouldBe401AndNeverStartTheSyncAsync(string? sent, string? configured)
	{
		// Arrange
		var sync = new RecordingSyncService();
		await using var host = new InternalSyncHost(sync, configured);
		using var client = host.CreateClient();
		using var request = Post(sent);

		// Act
		using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
		sync.Triggers.ShouldBeEmpty();
	}

	[Fact]
	public async Task WithoutDatabaseShouldBe503Async()
	{
		// Arrange
		await using var factory = AutonomicsWebApplicationFactory.WithoutDatabase();
		using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
		using var request = Post(AutonomicsWebApplicationFactory.ApiToken);

		// Act
		using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
	}

	private static HttpRequestMessage Post(string? token)
	{
		var request = new HttpRequestMessage(HttpMethod.Post, new Uri(Path, UriKind.Relative));
		if (token is not null)
		{
			request.Headers.Add(TokenHeader, token);
		}

		return request;
	}

	private sealed class InternalSyncHost : IAsyncDisposable
	{
		private readonly AutonomicsWebApplicationFactory _parent = new();
		private readonly WebApplicationFactory<Program> _child;

		public InternalSyncHost(RecordingSyncService sync, string? configuredToken = null)
		{
			_child = _parent.WithWebHostBuilder(builder =>
			{
				if (configuredToken is not null)
				{
					builder.UseSetting("ApiToken:Token", configuredToken);
				}

				builder.ConfigureTestServices(services =>
				{
					services.RemoveAll<ISyncService>();
					services.AddSingleton<ISyncService>(sync);
				});
			});
		}

		public HttpClient CreateClient() => _child.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

		public async ValueTask DisposeAsync()
		{
			await _child.DisposeAsync();
			await _parent.DisposeAsync();
		}
	}
}
