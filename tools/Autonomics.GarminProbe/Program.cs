using Autonomics.GarminProbe.Hosting;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Autonomics.GarminProbe;

internal static class Program
{
	internal static async Task<int> Main(string[] args)
	{
		var builder = ProbeHostBuilderFactory.Create(args);
		using var host = builder.Build();

		// Resolve before RunAsync: RunAsync disposes the provider on shutdown.
		var service = host.Services.GetRequiredService<ProbeHostedService>();
		await host.RunAsync().ConfigureAwait(false);
		return service.ExitCode;
	}
}
