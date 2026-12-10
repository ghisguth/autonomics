using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Autonomics.GarminProbe.Hosting;

/// <summary>Runs the probe once and records the exit code Program.cs returns (0 only on GO). It fails closed.</summary>
public sealed class ProbeHostedService : BackgroundService
{
	private readonly ProbeRunner _runner;
	private readonly IHostApplicationLifetime _lifetime;
	private readonly ILogger<ProbeHostedService> _logger;

	public ProbeHostedService(ProbeRunner runner, IHostApplicationLifetime lifetime, ILogger<ProbeHostedService> logger)
	{
		_runner = runner;
		_lifetime = lifetime;
		_logger = logger;
	}

	public int ExitCode { get; private set; } = 1;

	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		try
		{
			ExitCode = await _runner.RunAsync(stoppingToken).ConfigureAwait(false);
		}
		catch (Exception ex) when (ex is InvalidOperationException or IOException or OperationCanceledException)
		{
			// Only the exception type is logged: a message could carry a request detail.
			_logger.LogError("The probe failed with {ExceptionType}.", ex.GetType().Name);
			ExitCode = 1;
		}
		finally
		{
			_lifetime.StopApplication();
		}
	}
}
