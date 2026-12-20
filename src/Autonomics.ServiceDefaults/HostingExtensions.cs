using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;

using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Autonomics.ServiceDefaults;

/// <summary>
/// Shared host wiring (configuration, OpenTelemetry, and health checks) used by every Autonomics
/// host — the API today, any future worker. Keeping it in one library means each host gets identical
/// observability and health-probe behavior with no copy-paste. Adapted from LetUsCook.
/// </summary>
public static class HostingExtensions
{
	/// <summary>
	/// Registers the Autonomics service defaults: the optional ConfigMap settings file, the key-per-file
	/// secrets folder, single-line UTC console logging, OpenTelemetry (logs, metrics, traces), and the
	/// liveness self-check. Readiness checks (the databases) are added by the host that owns them.
	/// </summary>
	/// <param name="builder">The host application builder.</param>
	/// <returns>The same <paramref name="builder"/> for chaining.</returns>
	public static IHostApplicationBuilder AddServiceDefaults(this IHostApplicationBuilder builder)
	{
		ArgumentNullException.ThrowIfNull(builder);

		builder.Configuration.AddJsonFile("/etc/autonomics/appsettings.json", optional: true, reloadOnChange: true);

		// k8s Secrets mounted as a projected volume (one file per key) surface as configuration keys; a
		// filename with a double underscore (e.g. ApiToken__Token) is normalized to the nested ApiToken:Token
		// shape by the provider. Optional — silent no-op with nothing mounted (docs/infra/SECRETS.md).
		builder.Configuration.AddKeyPerFile("/etc/secrets", optional: true);

		// A k8s pod's stdout has no timestamps of its own (`kubectl logs` doesn't add them either
		// unless asked with --timestamps), so the default console formatter's untimestamped
		// "info: Category[0]\n      Message" output makes it impossible to tell a healthy, idling
		// process from a stuck one, or to correlate a log line with anything else. The defaults below
		// match appsettings.json Logging:Console:FormatterOptions (single line, UTC-timestamped) and are
		// overridden by it; they only take effect if that section is ever missing from configuration.
		builder.Logging.AddSimpleConsole(options =>
		{
			options.SingleLine = true;
			options.IncludeScopes = true;
			options.TimestampFormat = "yyyy'-'MM'-'dd'T'HH':'mm':'ss'.'fffffffzzz ";
			options.UseUtcTimestamp = true;
			options.ColorBehavior = LoggerColorBehavior.Default;
		});
		builder.Services.Configure<SimpleConsoleFormatterOptions>(builder.Configuration.GetSection("Logging:Console:FormatterOptions"));

		builder.ConfigureOpenTelemetry();

		builder.Services.AddHealthChecks()
			.AddCheck("self", () => HealthCheckResult.Healthy(), ["live"]);

		return builder;
	}

	/// <summary>
	/// Configures OpenTelemetry logging, metrics, and tracing, attributing every signal to the
	/// service named by <c>OTEL_SERVICE_NAME</c> (defaulting to <c>Autonomics</c>) in the
	/// <c>autonomics</c> namespace, and exports over OTLP when an endpoint is configured.
	/// </summary>
	/// <param name="builder">The host application builder.</param>
	/// <returns>The same <paramref name="builder"/> for chaining.</returns>
	public static IHostApplicationBuilder ConfigureOpenTelemetry(this IHostApplicationBuilder builder)
	{
		ArgumentNullException.ThrowIfNull(builder);

		builder.Logging.AddOpenTelemetry(logging =>
		{
			logging.IncludeFormattedMessage = true;
			logging.IncludeScopes = true;
		});

		builder.Services.AddOpenTelemetry()
			.ConfigureResource(resource => resource
				.AddService(builder.Configuration.GetValue<string>("OTEL_SERVICE_NAME") ?? "Autonomics")
				.AddAttributes(new[]
				{
					new KeyValuePair<string, object>("service.namespace", "autonomics")
				}))
			.WithMetrics(metrics =>
			{
				metrics.AddAspNetCoreInstrumentation()
					.AddHttpClientInstrumentation()
					.AddRuntimeInstrumentation()
					.AddMeter(AutonomicsMetrics.MeterName)
					.AddMeter("Npgsql");
			})
			.WithTracing(tracing =>
			{
				tracing.SetSampler(new AlwaysOnSampler());

				tracing.AddAspNetCoreInstrumentation()
					.AddHttpClientInstrumentation()
					.AddProcessor(sp => new SpanRedactionProcessor(sp.GetServices<ISpanRedactor>()));

				Npgsql.TracerProviderBuilderExtensions.AddNpgsql(tracing);
			});

		builder.AddOpenTelemetryExporters();

		return builder;
	}

	/// <summary>
	/// Maps the Kubernetes probe endpoints (<c>/healthz</c>, <c>/livez</c>, <c>/readyz</c>) plus a
	/// JSON <c>/health</c> endpoint that reports per-check status — the surface the k8s probes and the
	/// end-to-end smoke tests use.
	/// </summary>
	/// <param name="app">The web application.</param>
	/// <returns>The same <paramref name="app"/> for chaining.</returns>
	public static WebApplication MapDefaultEndpoints(this WebApplication app)
	{
		ArgumentNullException.ThrowIfNull(app);

		app.MapHealthChecks("/healthz");

		app.MapHealthChecks("/livez", new HealthCheckOptions
		{
			Predicate = r => r.Tags.Contains("live")
		});

		app.MapHealthChecks("/readyz", new HealthCheckOptions
		{
			Predicate = r => r.Tags.Contains("ready")
		});

		app.MapHealthChecks("/health", new HealthCheckOptions
		{
			ResponseWriter = async (context, report) =>
			{
				context.Response.ContentType = "application/json";
				var response = new
				{
					status = report.Status.ToString(),
					checks = report.Entries.Select(entry => new
					{
						name = entry.Key,
						status = entry.Value.Status.ToString(),
						description = entry.Value.Description,
						duration = entry.Value.Duration
					}),
					totalDuration = report.TotalDuration
				};

				await context.Response.WriteAsJsonAsync(response, context.RequestAborted);
			}
		});

		return app;
	}

	private static IHostApplicationBuilder AddOpenTelemetryExporters(this IHostApplicationBuilder builder)
	{
		var useOtlpExporter = !string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]);

		if (useOtlpExporter)
		{
			builder.Services.AddOpenTelemetry()
				.WithMetrics(metrics => metrics.AddOtlpExporter())
				.WithTracing(tracing => tracing.AddOtlpExporter());
			builder.Logging.AddOpenTelemetry(logging => logging.AddOtlpExporter());
		}

		return builder;
	}
}
