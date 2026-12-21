using Autonomics.Garmin.Connect;
using Autonomics.Models;
using Autonomics.Storage;
using Autonomics.Sync;
using Autonomics.Testing;

using Microsoft.Extensions.DependencyInjection;

using OpenTelemetry;
using OpenTelemetry.Metrics;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

/// <summary>
/// The Garmin-sync instruments on the Autonomics meter, read through the app's real OpenTelemetry pipeline (the
/// NpgsqlMetricsTests pattern on the component host): a manual run exports the runs counter with its tags, the run
/// duration and the last-success gauge, and runs skipped on the cool-down — the main path and a backfill chunk's —
/// export the skipped status.
/// </summary>
public sealed class SyncMetricsTests(PostgresFixture postgres)
{
	[Fact]
	public async Task ManualRunShouldExportTheRunDurationAndLastSuccessAsync()
	{
		// Arrange
		using var collector = new SyncMetricCollector();
		await using var harness = await SyncHarness.CreateAsync(postgres, configure: CollectMetricsFrom(collector));

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Succeeded);
		harness.Services.GetRequiredService<MeterProvider>().ForceFlush().ShouldBeTrue();
		var runs = collector.Points("autonomics.sync.runs");
		runs.ShouldContain(p => p.Tags.GetValueOrDefault("sync_status") == "succeeded" && p.Tags.GetValueOrDefault("sync_trigger") == "manual" && p.Value >= 1);
		var durations = collector.Points("autonomics.sync.run.duration");
		durations.ShouldContain(p => p.Tags.GetValueOrDefault("sync_status") == "succeeded" && p.Tags.GetValueOrDefault("sync_trigger") == "manual" && p.Unit == "ms" && p.Count >= 1);
		var gauge = collector.Points("autonomics.sync.last_success.timestamp");
		gauge.ShouldNotBeEmpty("the succeeded run stamped the last success");
		gauge.ShouldAllBe(p => p.Unit == "s" && p.Value > 0);
	}

	[Fact]
	public async Task CoolDownSkippedRunShouldExportTheSkippedStatusAsync()
	{
		// Arrange
		using var collector = new SyncMetricCollector();
		await using var harness = await SyncHarness.CreateAsync(postgres, configure: CollectMetricsFrom(collector));

		// A failed run at an instant no other harness runs at: the gauge must not carry it — only a succeeded run
		// stamps, or a day of failed runs would keep the stale alert quiet.
		harness.Time.SetUtcNow(new DateTimeOffset(2027, 1, 15, 6, 30, 0, TimeSpan.Zero));
		harness.Garmin.Session.Daily = (key, _) => key == "hrv" ? new GarminFetchFailed<string>(GarminFetchFailure.Blocked, null) : null;
		var first = await harness.RunAsync();

		// Act
		first.Status.ShouldBe(SyncRunStatus.Failed);
		harness.Time.Advance(TimeSpan.FromMinutes(29));
		harness.Garmin.Session.Daily = (_, _) => null;
		harness.Garmin.Session.Stopped = null;
		var skipped = await harness.Sync.StartAsync(SyncTrigger.Manual, TestContext.Current.CancellationToken);

		// Assert
		var row = skipped.ShouldBeOfType<SyncSkipped>().Run;
		row.Status.ShouldBe(SyncRunStatus.Skipped);
		row.Error.ShouldBe("CoolingDown");
		harness.Services.GetRequiredService<MeterProvider>().ForceFlush().ShouldBeTrue();
		var runs = collector.Points("autonomics.sync.runs");
		runs.ShouldContain(p => p.Tags.GetValueOrDefault("sync_status") == "failed" && p.Tags.GetValueOrDefault("sync_trigger") == "manual");
		runs.ShouldContain(p => p.Tags.GetValueOrDefault("sync_status") == "skipped" && p.Tags.GetValueOrDefault("sync_trigger") == "manual");
		collector.Points("autonomics.sync.last_success.timestamp").ShouldNotContain(p => p.Value == first.StartedAt.ToUnixTimeSeconds());
	}

	[Fact]
	public async Task PartialRunShouldExportThePartialStatusAsync()
	{
		// Arrange
		using var collector = new SyncMetricCollector();
		await using var harness = await SyncHarness.CreateAsync(postgres, configure: CollectMetricsFrom(collector));
		harness.Garmin.Session.Daily = (key, day) => key == "steps" && day == new DateOnly(2026, 12, 8) ? new GarminFetchFailed<string>(GarminFetchFailure.ServerError, null) : key == "hrv" ? new GarminNoData<string>() : null;

		// Act
		var run = await harness.RunAsync();

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Partial);
		harness.Services.GetRequiredService<MeterProvider>().ForceFlush().ShouldBeTrue();
		collector.Points("autonomics.sync.runs").ShouldContain(p => p.Tags.GetValueOrDefault("sync_status") == "partial" && p.Tags.GetValueOrDefault("sync_trigger") == "manual");
	}

	[Fact]
	public async Task CatchUpRunShouldExportTheCatchUpTriggerAsync()
	{
		// Arrange
		using var collector = new SyncMetricCollector();
		await using var harness = await SyncHarness.CreateAsync(postgres, configure: CollectMetricsFrom(collector));

		// Act
		var start = await harness.Sync.StartAsync(SyncTrigger.CatchUp, TestContext.Current.CancellationToken);
		var run = await start.ShouldBeOfType<SyncStarted>().Completion.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);

		// Assert
		run.Status.ShouldBe(SyncRunStatus.Succeeded);
		harness.Services.GetRequiredService<MeterProvider>().ForceFlush().ShouldBeTrue();
		collector.Points("autonomics.sync.runs").ShouldContain(p => p.Tags.GetValueOrDefault("sync_status") == "succeeded" && p.Tags.GetValueOrDefault("sync_trigger") == "catchUp");
	}

	[Fact]
	public async Task ARunAfterARestartShouldSeedTheGaugeFromTheStoredLastSuccessAsync()
	{
		// Arrange
		using var collector = new SyncMetricCollector();
		await using var harness = await SyncHarness.CreateAsync(postgres, configure: CollectMetricsFrom(collector));

		// A last success no run of this process can produce: the real store, at an instant the fake clock has not
		// reached — the value a restarted process recovers at its first run, the stale alert's no-data rationale.
		var stored = new DateTimeOffset(2027, 1, 8, 6, 30, 0, TimeSpan.Zero);
		harness.Time.SetUtcNow(stored);
		var runs = harness.Services.GetRequiredService<ISyncRunStore>();
		var seeded = await runs.StartRunAsync(SyncTrigger.Schedule, DateOnly.FromDateTime(stored.Date), DateOnly.FromDateTime(stored.Date), "Connected", TestContext.Current.CancellationToken);
		await runs.FinishRunAsync(seeded.Id, new SyncRunFinish(SyncRunStatus.Succeeded, null, 0, 0, 0, "{}", null), TestContext.Current.CancellationToken);

		// Act: a run that fails never stamps, so the gauge can only carry the stored success through the seed.
		harness.Garmin.Session.Daily = (key, _) => key == "hrv" ? new GarminFetchFailed<string>(GarminFetchFailure.Blocked, null) : null;
		var start = await harness.Sync.StartAsync(SyncTrigger.Manual, TestContext.Current.CancellationToken);
		var failed = await start.ShouldBeOfType<SyncStarted>().Completion.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);

		// Assert
		failed.Status.ShouldBe(SyncRunStatus.Failed);
		harness.Services.GetRequiredService<MeterProvider>().ForceFlush().ShouldBeTrue();
		collector.Points("autonomics.sync.last_success.timestamp").ShouldContain(p => p.Value == stored.ToUnixTimeSeconds());
	}

	[Fact]
	public async Task BackfillChunkSkippedDuringThePauseShouldExportTheSkippedStatusAsync()
	{
		// Arrange
		using var collector = new SyncMetricCollector();
		await using var harness = await SyncHarness.CreateAsync(postgres, configure: CollectMetricsFrom(collector), backfillPause: "00:10:00");

		// Act
		var start = await harness.Sync.StartBackfillAsync(new DateOnly(2026, 10, 20), TestContext.Current.CancellationToken);
		var started = start.ShouldBeOfType<SyncStarted>();
		await harness.Clock.TimerCreatedAsync(0).WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);

		// A scheduled run during the pause hits the scripted 429 and records the stop; the job's next chunk is then skipped (SyncBackfillComponentTests' recipe).
		harness.Garmin.Session.Daily = (key, _) => key == "hrv" ? new GarminFetchFailed<string>(GarminFetchFailure.RateLimited, null) : null;
		var duringPause = await harness.Sync.StartAsync(SyncTrigger.Schedule, TestContext.Current.CancellationToken);
		var scheduled = await duringPause.ShouldBeOfType<SyncStarted>().Completion.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);
		scheduled.Status.ShouldBe(SyncRunStatus.Failed);

		// Step the fake clock once per pause the job creates until the job completes.
		for (var index = 0; !started.Completion.IsCompleted; index++)
		{
			var next = harness.Clock.TimerCreatedAsync(index);
			await Task.WhenAny(next, started.Completion).Unwrap().WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);
			if (started.Completion.IsCompleted)
			{
				break;
			}

			harness.Time.Advance(TimeSpan.FromMinutes(11));
		}

		var finished = await started.Completion.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);

		// Assert
		finished.Status.ShouldBe(SyncRunStatus.Skipped);
		harness.Services.GetRequiredService<MeterProvider>().ForceFlush().ShouldBeTrue();
		var runs = collector.Points("autonomics.sync.runs");
		runs.ShouldContain(p => p.Tags.GetValueOrDefault("sync_status") == "skipped" && p.Tags.GetValueOrDefault("sync_trigger") == "backfill");

		// The during-pause scheduled run reaches the finish point too: its failure exports as schedule/failed.
		runs.ShouldContain(p => p.Tags.GetValueOrDefault("sync_status") == "failed" && p.Tags.GetValueOrDefault("sync_trigger") == "schedule");
	}

	// The reader the app's own meter pipeline collects with: the real host builds it, so no SyncService seam is needed.
	private static Action<IServiceCollection> CollectMetricsFrom(SyncMetricCollector collector) =>
		services => services.ConfigureOpenTelemetryMeterProvider(metrics => metrics.AddReader(new BaseExportingMetricReader(collector)));

	private sealed class SyncMetricCollector : BaseExporter<Metric>
	{
		// Name, unit, tag values as text, value (a sum's sum, a gauge's last value, a histogram's sum) and a histogram's observation count.
		private readonly List<(string Name, string? Unit, Dictionary<string, string> Tags, double Value, long Count)> _points = [];
		private readonly object _gate = new();

		public override ExportResult Export(in Batch<Metric> batch)
		{
			foreach (var metric in batch)
			{
				// Only the app's own instruments: the host also exports ASP.NET, Npgsql and runtime series.
				if (!metric.Name.StartsWith("autonomics.", StringComparison.Ordinal))
				{
					continue;
				}

				foreach (var point in metric.GetMetricPoints())
				{
					var tags = new Dictionary<string, string>();
					foreach (var tag in point.Tags)
					{
						tags[tag.Key] = tag.Value?.ToString() ?? string.Empty;
					}

					double value;
					var count = 0L;
					if (metric.MetricType == MetricType.Histogram)
					{
						value = point.GetHistogramSum();
						count = point.GetHistogramCount();
					}
					else if (metric.MetricType == MetricType.LongSum)
					{
						value = point.GetSumLong();
					}
					else if (metric.MetricType == MetricType.LongGauge)
					{
						value = point.GetGaugeLastValueLong();
					}
					else
					{
						// Unreachable behind the name filter: the three instruments are a counter, a histogram and a gauge.
						continue;
					}

					lock (_gate)
					{
						_points.Add((metric.Name, metric.Unit, tags, value, count));
					}
				}
			}

			return ExportResult.Success;
		}

		public List<(string Name, string? Unit, Dictionary<string, string> Tags, double Value, long Count)> Points(string name)
		{
			lock (_gate)
			{
				return _points.FindAll(p => p.Name == name);
			}
		}
	}
}
