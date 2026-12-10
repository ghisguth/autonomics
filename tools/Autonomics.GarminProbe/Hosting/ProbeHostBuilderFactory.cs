using Autonomics.Console;
using Autonomics.GarminProbe.Protocol;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Autonomics.GarminProbe.Hosting;

/// <summary>Builds the probe's host: the one composition root that Program.cs and the tests share. Logging is always Error and there is no debug flag, so nothing but the evidence block reaches standard output.</summary>
public static class ProbeHostBuilderFactory
{
	public static HostApplicationBuilder Create(string[] args)
	{
		ArgumentNullException.ThrowIfNull(args);
		var builder = Host.CreateApplicationBuilder(args);

		builder.Logging.ClearProviders();
		builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);
		builder.Logging.SetMinimumLevel(LogLevel.Error);
		builder.Logging.AddFilter("Microsoft", LogLevel.Warning);

		builder.Services.AddSingleton<IRichConsole, RichConsole>();
		builder.Services.AddSingleton(TimeProvider.System);
		builder.Services.AddSingleton<IProbeTerminal, ConsoleTerminal>();
		builder.Services.AddSingleton(ProbeCommandLine.Parse(args));
		builder.Services.AddSingleton<HttpMessageHandler>(_ => ProbeHandlerFactory.Create());
		builder.Services.AddSingleton<ProbeRunner>();
		builder.Services.AddSingleton<ProbeHostedService>();
		builder.Services.AddHostedService(sp => sp.GetRequiredService<ProbeHostedService>());
		return builder;
	}
}
