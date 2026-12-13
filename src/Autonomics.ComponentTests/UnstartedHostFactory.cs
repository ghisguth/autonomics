using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;

namespace Autonomics.ComponentTests;

/// <summary>
/// Builds the host without starting it, so a test can drive the start itself and assert the host's own startup
/// failure instead of the exception the factory's failure-time disposal lets win under parallel load.
/// </summary>
public sealed class UnstartedHostFactory : AutonomicsWebApplicationFactory
{
	private readonly Action<IWebHostBuilder> _configure;
	private IHost? _host;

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
	/// <returns>The built, unstarted host.</returns>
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
	}

	/// <inheritdoc />
	protected override IHost CreateHost(IHostBuilder builder)
	{
		ArgumentNullException.ThrowIfNull(builder);
		_host = builder.Build();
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
		}
	}
}
