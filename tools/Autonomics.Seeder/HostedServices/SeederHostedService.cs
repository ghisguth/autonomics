using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Console;
using Autonomics.Seeder.Commands;
using Autonomics.Seeder.Options;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Autonomics.Seeder.HostedServices;

public sealed class SeederHostedService(
	IEnumerable<ISeederCommand> commands,
	IOptions<SeederOptions> options,
	IHostApplicationLifetime lifetime,
	ILogger<SeederHostedService> logger,
	IRichConsole richConsole) : BackgroundService
{
	public int ExitCode { get; private set; } = 1;

	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		try
		{
			var commandName = options.Value.Command;
			var command = commands.FirstOrDefault(c => string.Equals(c.Name, commandName, StringComparison.Ordinal));
			if (command is null)
			{
				richConsole.WriteBadge(StatusBadge.Error, $"Unknown command '{commandName}'.");
				ExitCode = 1;
				return;
			}

			ExitCode = await command.ExecuteAsync(stoppingToken).ConfigureAwait(false);
		}
		catch (OperationCanceledException)
		{
			logger.LogWarning("Seeder operation was cancelled.");
			richConsole.WriteLine();
			richConsole.WriteBadge(StatusBadge.Warning, "Seeder operation cancelled by user.");
			ExitCode = 130;
		}
#pragma warning disable CA1031 // Catch general exception for CLI exit code and error badge formatting
		catch (Exception ex)
#pragma warning restore CA1031
		{
			logger.LogError(ex, "Seeder failed.");
			richConsole.WriteLine();
			richConsole.WriteBadge(StatusBadge.Error, $"Seeder failed: {ex.Message}");
			if (ex.InnerException is not null)
			{
				richConsole.WriteLine($"   Details: {ex.InnerException.Message}");
			}

			ExitCode = 1;
		}
		finally
		{
			lifetime.StopApplication();
		}
	}
}
