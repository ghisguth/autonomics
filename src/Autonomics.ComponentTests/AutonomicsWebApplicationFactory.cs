using Autonomics.Storage;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace Autonomics.ComponentTests;

/// <summary>
/// Boots the real app in-process. Connection strings get dummy values so the real storage registration runs; only the
/// EF provider is swapped for EF in-memory, the Npgsql health checks are dropped, and hosted services are removed.
/// </summary>
public sealed class AutonomicsWebApplicationFactory : WebApplicationFactory<Program>
{
	/// <summary>The API token configured for the app under test.</summary>
	public const string ApiToken = "component-test-token";

	/// <summary>The text of the stand-in <c>index.html</c> the app serves for client routes.</summary>
	public const string IndexMarker = "autonomics-component-test-index";

	private readonly string _webRoot = Path.Combine(Path.GetTempPath(), "autonomics-tests", $"wwwroot-{Guid.NewGuid():N}");
	private readonly string _databaseName = $"autonomics-{Guid.NewGuid():N}";

	/// <inheritdoc />
	protected override void ConfigureWebHost(IWebHostBuilder builder)
	{
		ArgumentNullException.ThrowIfNull(builder);

		builder.UseEnvironment(Environments.Production);

		// The Vite build is not part of the test host, so a temporary wwwroot stands in for it.
		Directory.CreateDirectory(_webRoot);
		File.WriteAllText(Path.Combine(_webRoot, "index.html"), $"<!doctype html><title>{IndexMarker}</title>");
		builder.UseWebRoot(_webRoot);

		// UseSetting (not ConfigureAppConfiguration) so Program.cs sees the values while it registers services.
		builder.UseSetting("ConnectionStrings:Postgres", "Host=unused.invalid;Database=autonomics");
		builder.UseSetting("ConnectionStrings:PostgresBlobs", "Host=unused.invalid;Database=autonomics-blobs");
		builder.UseSetting("ApiToken:Token", ApiToken);

		// Quiet test output: warnings and errors only.
		builder.UseSetting("Logging:LogLevel:Default", "Warning");

		builder.ConfigureTestServices(services =>
		{
			ReplaceWithInMemory<AutonomicsDbContext>(services, _databaseName);
			ReplaceWithInMemory<BlobDbContext>(services, _databaseName + "-blobs");
			services.RemoveAll<IHostedService>();
			services.Configure<HealthCheckServiceOptions>(options =>
			{
				var npgsql = options.Registrations.Where(r => r.Name.StartsWith("postgres", StringComparison.Ordinal)).ToList();
				foreach (var registration in npgsql)
				{
					options.Registrations.Remove(registration);
				}
			});
		});
	}

	/// <inheritdoc />
	protected override void Dispose(bool disposing)
	{
		base.Dispose(disposing);
		if (disposing && Directory.Exists(_webRoot))
		{
			Directory.Delete(_webRoot, recursive: true);
		}
	}

	private static void ReplaceWithInMemory<TContext>(IServiceCollection services, string databaseName)
		where TContext : DbContext
	{
		services.RemoveAll<IDbContextFactory<TContext>>();
		services.RemoveAll<DbContextOptions<TContext>>();
		services.RemoveAll<IDbContextOptionsConfiguration<TContext>>();
		services.AddDbContextFactory<TContext>(options => options.UseInMemoryDatabase(databaseName));
	}
}
