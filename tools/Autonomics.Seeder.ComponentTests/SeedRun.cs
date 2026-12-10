using System.Text.RegularExpressions;

using Autonomics.Console;
using Autonomics.Seeder.HostedServices;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace Autonomics.Seeder.ComponentTests;

/// <summary>The outcome of one run of the shipped seeder host.</summary>
public sealed partial record SeedRun(int ExitCode, string Output)
{
	/// <summary>Runs <c>seed</c> through the shipped host against a test database.</summary>
	public static Task<SeedRun> ExecuteAsync(string connection, string dataRoot, FakeTimeProvider time, params string[] extraArguments) =>
		ExecuteCommandAsync("seed", connection, dataRoot, time, extraArguments);

	/// <summary>Runs one command (<c>seed</c>, <c>blobs-seed</c>) through the shipped host against a test database.</summary>
	public static async Task<SeedRun> ExecuteCommandAsync(string command, string connection, string dataRoot, FakeTimeProvider time, params string[] extraArguments)
	{
		var builder = SeederHostBuilderFactory.Create([command, "--data", dataRoot, "--connection", connection, .. extraArguments]);

		// The host's console logger would print an expected failure ("Seeder failed ... Connection refused") into the test run's output on a green run, which reads like a flake; the outcome is asserted from the exit code and the rich console.
		builder.Logging.ClearProviders();
		var output = new StringWriter();
		builder.Services.RemoveAll<IRichConsole>();
		builder.Services.AddSingleton<IRichConsole>(new RichConsole(output));
		builder.Services.RemoveAll<TimeProvider>();
		builder.Services.AddSingleton<TimeProvider>(time);
		using var host = builder.Build();
		var service = host.Services.GetRequiredService<SeederHostedService>();
		using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(120));
		await host.StartAsync(cts.Token);
		await host.WaitForShutdownAsync(cts.Token);
		return new SeedRun(service.ExitCode, Ansi().Replace(output.ToString(), string.Empty));
	}

	/// <summary>Reads one row of the before/after table: Before, Inserted, Updated, KeptSync, Unchanged, After.</summary>
	public long[] Row(string table)
	{
		var line = Output.Split('\n').Single(l => l.Contains($"│ {table}", StringComparison.Ordinal));
		return [.. line.Split('│', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Skip(1)
			.Select(c => long.Parse(c.Replace(",", string.Empty, StringComparison.Ordinal).Replace("+", string.Empty, StringComparison.Ordinal), System.Globalization.CultureInfo.InvariantCulture))];
	}

	[GeneratedRegex("\u001b\\[[0-9;]*[A-Za-z]")]
	private static partial Regex Ansi();
}
