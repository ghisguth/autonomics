using System;
using System.Threading.Tasks;

using Autonomics.Seeder.HostedServices;
using Autonomics.Seeder.Options;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Autonomics.Seeder;

internal static class Program
{
	internal static async Task<int> Main(string[] args)
	{
		if (Array.Exists(args, a => a.Equals("--help", StringComparison.OrdinalIgnoreCase) || a.Equals("-h", StringComparison.OrdinalIgnoreCase)))
		{
			SeederUsage.Print();
			return 0;
		}

		var builder = SeederHostBuilderFactory.Create(args);
		using var host = builder.Build();

		// Resolve before RunAsync: RunAsync disposes the provider on shutdown.
		var seederHostedService = host.Services.GetRequiredService<SeederHostedService>();
		await host.RunAsync().ConfigureAwait(false);
		return seederHostedService.ExitCode;
	}
}
