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

	private readonly string _databaseName = $"autonomics-{Guid.NewGuid():N}";

	/// <inheritdoc />
	protected override void ConfigureWebHost(IWebHostBuilder builder)
	{
		ArgumentNullException.ThrowIfNull(builder);

		builder.UseEnvironment(Environments.Production);

		// UseSetting (not ConfigureAppConfiguration) so Program.cs sees the values while it registers services.
		builder.UseSetting("ConnectionStrings:Postgres", "Host=unused.invalid;Database=autonomics");
		builder.UseSetting("ConnectionStrings:PostgresBlobs", "Host=unused.invalid;Database=autonomics-blobs");
		builder.UseSetting("ApiToken:Token", ApiToken);

		// Quiet test output: warnings and errors only; the test host has no wwwroot, so its missing-WebRootPath warning is noise.
		builder.UseSetting("Logging:LogLevel:Default", "Warning");
		builder.UseSetting("Logging:LogLevel:Microsoft.AspNetCore.StaticFiles", "Error");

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

	private static void ReplaceWithInMemory<TContext>(IServiceCollection services, string databaseName)
		where TContext : DbContext
	{
		services.RemoveAll<IDbContextFactory<TContext>>();
		services.RemoveAll<DbContextOptions<TContext>>();
		services.RemoveAll<IDbContextOptionsConfiguration<TContext>>();
		services.AddDbContextFactory<TContext>(options => options.UseInMemoryDatabase(databaseName));
	}
}
