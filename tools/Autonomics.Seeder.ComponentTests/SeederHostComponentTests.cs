using Autonomics.Console;
using Autonomics.Seeder.Commands;
using Autonomics.Seeder.HostedServices;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

using Shouldly;

using Xunit;

namespace Autonomics.Seeder.ComponentTests;

public sealed class SeederHostComponentTests
{
	[Fact]
	public async Task TheShippedHostShouldRunTheNamedCommandAndReturnItsExitCodeAsync()
	{
		// Arrange: the shipped composition root, with only the commands swapped.
		var builder = SeederHostBuilderFactory.Create(["seed", "--data", "/unused"]);
		var command = new FakeCommand("seed", exitCode: 0);
		builder.Services.RemoveAll<ISeederCommand>();
		builder.Services.AddSingleton<ISeederCommand>(command);

		// Act
		var exitCode = await RunAsync(builder);

		// Assert
		command.Ran.ShouldBeTrue();
		exitCode.ShouldBe(0);
	}

	[Fact]
	public async Task AnUnknownCommandShouldExitWithOneAsync()
	{
		// Arrange
		var builder = SeederHostBuilderFactory.Create(["no-such-command"]);

		// Act
		var exitCode = await RunAsync(builder);

		// Assert
		exitCode.ShouldBe(1);
	}

	[Fact]
	public async Task SyncShouldFailUntilItIsImplementedAsync()
	{
		// Arrange: the real sync command, which must not pretend to succeed.
		var builder = SeederHostBuilderFactory.Create(["sync"]);

		// Act
		var exitCode = await RunAsync(builder);

		// Assert
		exitCode.ShouldBe(1);
	}

	[Fact]
	public async Task BlobsSeedShouldFailAndNameItsTaskUntilItIsImplementedAsync()
	{
		// Arrange: the real blobs-seed command, which used to be a stub that exited 0.
		var builder = SeederHostBuilderFactory.Create(["blobs-seed"]);
		var output = new StringWriter();

		// Act
		var exitCode = await RunAsync(builder, output);

		// Assert
		exitCode.ShouldBe(1);
		output.ToString().ShouldContain("'blobs-seed' is not implemented yet (task M0.6).");
	}

	private static async Task<int> RunAsync(HostApplicationBuilder builder, TextWriter? output = null)
	{
		builder.Services.RemoveAll<IRichConsole>();
		builder.Services.AddSingleton<IRichConsole>(new RichConsole(output ?? TextWriter.Null));
		using var host = builder.Build();
		var service = host.Services.GetRequiredService<SeederHostedService>();
		using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
		await host.StartAsync(cts.Token);
		await host.WaitForShutdownAsync(cts.Token);
		return service.ExitCode;
	}

	private sealed class FakeCommand : ISeederCommand
	{
		private readonly int _exitCode;

		public FakeCommand(string name, int exitCode)
		{
			Name = name;
			_exitCode = exitCode;
		}

		public string Name { get; }

		public bool Ran { get; private set; }

		public Task<int> ExecuteAsync(CancellationToken cancellationToken)
		{
			Ran = true;
			return Task.FromResult(_exitCode);
		}
	}
}
