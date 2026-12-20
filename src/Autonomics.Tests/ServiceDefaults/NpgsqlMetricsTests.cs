using System.Diagnostics.Metrics;

using Autonomics.ServiceDefaults;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using OpenTelemetry;
using OpenTelemetry.Metrics;

using Shouldly;

using Xunit;

namespace Autonomics.Tests.ServiceDefaults;

/// <summary>Proves the metrics pipeline listens to the Npgsql meter, so the Database panels of the Grafana dashboard have data.</summary>
public sealed class NpgsqlMetricsTests
{
	[Fact]
	public void ConfigureOpenTelemetryShouldExportInstrumentsOfTheNpgsqlMeter()
	{
		List<string> exported = [];
		var builder = Host.CreateApplicationBuilder();
		builder.ConfigureOpenTelemetry();
		builder.Services.ConfigureOpenTelemetryMeterProvider(metrics => metrics.AddReader(new BaseExportingMetricReader(new NameCollectingExporter(exported))));

		using var host = builder.Build();
		var provider = host.Services.GetRequiredService<MeterProvider>();

		using var npgsql = new Meter("Npgsql");
		var counter = npgsql.CreateCounter<long>("db.client.test.count");
		counter.Add(1);
		provider.ForceFlush().ShouldBeTrue();

		exported.ShouldContain("db.client.test.count");
	}

	private sealed class NameCollectingExporter(List<string> names) : BaseExporter<Metric>
	{
		public override ExportResult Export(in Batch<Metric> batch)
		{
			foreach (var metric in batch)
			{
				names.Add(metric.Name);
			}

			return ExportResult.Success;
		}
	}
}
