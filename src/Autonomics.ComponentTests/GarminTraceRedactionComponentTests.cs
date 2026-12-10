using System.Diagnostics;
using System.Net.Sockets;

using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using OpenTelemetry;
using OpenTelemetry.Trace;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

/// <summary>The spans of a Garmin Connect call reach the exporter without the display name that the Connect paths carry.</summary>
public sealed class GarminTraceRedactionComponentTests
{
	private const string Sentinel = "DISPLAY-NAME-SENTINEL";

	[Fact]
	public async Task ConnectSpansShouldNeverCarryTheDisplayNameAsync()
	{
		// Arrange
		using var logs = new ListLoggerProvider();
		using var collector = new CollectingProcessor();
		await using var parent = new AutonomicsWebApplicationFactory();
		await using var factory = parent.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
		{
			services.AddSingleton<ILoggerProvider>(logs);
			services.ConfigureOpenTelemetryTracerProvider((_, tracing) => tracing.AddProcessor(collector));
		}));
		using var client = factory.CreateClient();
		_ = factory.Services.GetRequiredService<TracerProvider>();
		using var handler = new SocketsHttpHandler { ConnectCallback = (_, _) => throw new SocketException((int)SocketError.ConnectionRefused) };
		using var http = new HttpClient(handler);

		// Act
		foreach (var path in new[] { $"/usersummary-service/usersummary/daily/{Sentinel}?calendarDate=2026-01-02", $"/personalrecord-service/personalrecord/prs/{Sentinel}" })
		{
			await Should.ThrowAsync<HttpRequestException>(() => http.GetAsync(new Uri("https://connect.test" + path), TestContext.Current.CancellationToken));
		}

		// Assert
		var spans = collector.Spans.Where(span => span.Contains("server.address=connect.test", StringComparison.Ordinal)).ToList();
		spans.Count.ShouldBe(2);
		spans.ShouldAllBe(span => !span.Contains(Sentinel, StringComparison.Ordinal));
		logs.Lines.ShouldNotContain(line => line.Contains(Sentinel, StringComparison.Ordinal));
		logs.StateAndScopes.ShouldNotContain(value => value.Contains(Sentinel, StringComparison.Ordinal));
	}

	private sealed class CollectingProcessor : BaseProcessor<Activity>
	{
		private readonly Lock _lock = new();
		private readonly List<string> _spans = [];

		public IReadOnlyList<string> Spans
		{
			get
			{
				lock (_lock)
				{
					return [.. _spans];
				}
			}
		}

		public override void OnEnd(Activity data)
		{
			ArgumentNullException.ThrowIfNull(data);
			var parts = new List<string> { data.DisplayName };
			parts.AddRange(data.TagObjects.Select(t => $"{t.Key}={t.Value}"));
			parts.AddRange(data.Events.SelectMany(e => e.Tags.Select(t => $"{t.Key}={t.Value}")));
			lock (_lock)
			{
				_spans.Add(string.Join('\n', parts));
			}
		}
	}
}
