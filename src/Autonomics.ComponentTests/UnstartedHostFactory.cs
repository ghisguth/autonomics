using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Autonomics.ComponentTests;

/// <summary>
/// Builds the host without starting it, so a test can drive the start itself and assert the host's own startup
/// failure instead of the exception the factory's failure-time disposal lets win under parallel load. The app's
/// entry point is held at the host's first start await until the test drives the start, so the entry point
/// cannot fail the host and dispose it (RunAsync's finally disposes on failure) before the test's own start runs.
/// </summary>
public sealed class UnstartedHostFactory : AutonomicsWebApplicationFactory
{
	private readonly Action<IWebHostBuilder> _configure;
	private readonly GatedHostLifetime _entryPointGate = new();
	private TestDrivenHost? _host;

	/// <summary>Initializes a new instance over EF in-memory.</summary>
	/// <param name="configure">Configures the web host after the factory's own settings.</param>
	public UnstartedHostFactory(Action<IWebHostBuilder> configure)
	{
		_configure = configure;
	}

	/// <summary>Initializes a new instance over the real main database.</summary>
	/// <param name="connectionString">The connection string of the migrated main database.</param>
	/// <param name="configure">Configures the web host after the factory's own settings.</param>
	public UnstartedHostFactory(string connectionString, Action<IWebHostBuilder> configure)
		: base(connectionString)
	{
		_configure = configure;
	}

	/// <summary>Builds the host without starting it; the caller drives the start.</summary>
	/// <returns>The built, unstarted host; the caller's thread drives its start, not the app's entry point.</returns>
	public IHost BuildHost()
	{
		StartServer();
		return _host!;
	}

	/// <inheritdoc />
	protected override void ConfigureWebHost(IWebHostBuilder builder)
	{
		ArgumentNullException.ThrowIfNull(builder);
		base.ConfigureWebHost(builder);
		_configure(builder);

		// The app's entry point would otherwise start the host itself, fail the start and dispose the host in
		// HostingAbstractionsHostExtensions.RunAsync's finally — a disposal that can land between BuildHost's
		// return and the test's own StartAsync prologue, which resolves services from the real host
		// (the ObjectDisposedException the full-suite host-start clusters surfaced). This lifetime holds the
		// entry point at Host.StartAsync's first await until the test drives the start.
		builder.ConfigureTestServices(services => services.AddSingleton<IHostLifetime>(_entryPointGate));
	}

	/// <inheritdoc />
	protected override IHost CreateHost(IHostBuilder builder)
	{
		ArgumentNullException.ThrowIfNull(builder);
		_host = new TestDrivenHost(builder.Build(), _entryPointGate.Release);
		return _host;
	}

	/// <inheritdoc />
	protected override void Dispose(bool disposing)
	{
		base.Dispose(disposing);
		if (disposing)
		{
			// The base stops and disposes this same host instance; disposing again is idempotent.
			_host?.Dispose();
			_entryPointGate.Dispose();
		}
	}

	/// <summary>
	/// The host <see cref="BuildHost"/> hands to the test. Its <see cref="StartAsync"/> runs
	/// the deferred host's prologue — resolving services from the real host — on the caller's thread and releases
	/// the entry point only afterwards, so the entry point's failure-time disposal can never beat that prologue.
	/// </summary>
	private sealed class TestDrivenHost : IHost
	{
		private readonly IHost _inner;
		private readonly Action _releaseEntryPoint;

		public TestDrivenHost(IHost inner, Action releaseEntryPoint)
		{
			_inner = inner;
			_releaseEntryPoint = releaseEntryPoint;
		}

		public IServiceProvider Services => _inner.Services;

		public Task StartAsync(CancellationToken cancellationToken = default)
		{
			// The deferred host runs synchronously up to its await on the entry point's start task; the gate opens
			// only after that prologue has run, so the entry point can fail the host and dispose it afterwards.
			var start = _inner.StartAsync(cancellationToken);
			_releaseEntryPoint();
			return start;
		}

		public Task StopAsync(CancellationToken cancellationToken) => _inner.StopAsync(cancellationToken);

		public void Dispose() => _inner.Dispose();
	}

	/// <summary>Holds <c>Host.StartAsync</c> at its first await — <c>IHostLifetime.WaitForStartAsync</c> — until released.</summary>
	private sealed class GatedHostLifetime : IHostLifetime, IDisposable
	{
		private readonly SemaphoreSlim _gate = new(0, int.MaxValue);

		public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

		public void Release() => _gate.Release();

		public async Task WaitForStartAsync(CancellationToken cancellationToken)
		{
			await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
			cancellationToken.ThrowIfCancellationRequested();
		}

		public void Dispose() => _gate.Dispose();
	}
}
