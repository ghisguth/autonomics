using Autonomics.Garmin.Auth;
using Autonomics.Garmin.Connect;
using Autonomics.Projections;
using Autonomics.ReadModels;
using Autonomics.Storage;
using Autonomics.Sync;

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
/// Boots the real app in-process. Connection strings get dummy values so the real storage registration runs; the EF
/// provider is swapped for EF in-memory (unless a real main connection string is given or <see
/// cref="WithUnreachableDatabase"/> keeps the real provider over the unreachable host), the Npgsql health checks are
/// dropped, and hosted services are removed.
/// </summary>
public class AutonomicsWebApplicationFactory : WebApplicationFactory<Program>
{
	/// <summary>The API token configured for the app under test.</summary>
	public const string ApiToken = "component-test-token";

	/// <summary>The text of the stand-in <c>index.html</c> the app serves for client routes.</summary>
	public const string IndexMarker = "autonomics-component-test-index";

	private readonly string _webRoot = Path.Combine(Path.GetTempPath(), "autonomics-tests", $"wwwroot-{Guid.NewGuid():N}");
	private readonly string _databaseName = $"autonomics-{Guid.NewGuid():N}";
	private readonly string? _connectionString;
	private readonly string? _blobConnectionString;
	private readonly TimeProvider? _timeProvider;
	private readonly bool _withoutDatabase;
	private readonly bool _unreachableDatabase;

	/// <summary>Initializes a new instance of the <see cref="AutonomicsWebApplicationFactory"/> class over EF in-memory.</summary>
	public AutonomicsWebApplicationFactory()
	{
	}

	/// <summary>Initializes a new instance of the <see cref="AutonomicsWebApplicationFactory"/> class over a real Postgres database.</summary>
	/// <param name="connectionString">The connection string of the main database (migrated, from the shared fixture).</param>
	/// <param name="timeProvider">The clock the app uses, or <see langword="null"/> for the system clock.</param>
	/// <param name="blobConnectionString">The connection string of a migrated blob database, or <see langword="null"/> for EF in-memory blobs.</param>
	public AutonomicsWebApplicationFactory(string connectionString, TimeProvider? timeProvider = null, string? blobConnectionString = null)
	{
		_connectionString = connectionString;
		_timeProvider = timeProvider;
		_blobConnectionString = blobConnectionString;
	}

	private AutonomicsWebApplicationFactory(bool withoutDatabase, bool unreachableDatabase)
	{
		_withoutDatabase = withoutDatabase;
		_unreachableDatabase = unreachableDatabase;
	}

	/// <summary>Creates a factory whose app has no main database registered, as when no connection string is configured.</summary>
	/// <returns>The factory.</returns>
	public static AutonomicsWebApplicationFactory WithoutDatabase() => new(withoutDatabase: true, unreachableDatabase: false);

	/// <summary>Creates a factory whose databases keep the real Npgsql provider over the unreachable default host, so a request throws at runtime.</summary>
	/// <returns>The factory.</returns>
	public static AutonomicsWebApplicationFactory WithUnreachableDatabase() => new(withoutDatabase: false, unreachableDatabase: true);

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
		builder.UseSetting("ConnectionStrings:Postgres", _connectionString ?? "Host=unused.invalid;Database=autonomics");
		builder.UseSetting("ConnectionStrings:PostgresBlobs", _blobConnectionString ?? "Host=unused.invalid;Database=autonomics-blobs");
		builder.UseSetting("ApiToken:Token", ApiToken);
		builder.UseSetting("Calendar:TimeZone", "America/Los_Angeles");

		// There are no default Garmin hosts, and the app refuses garmin.com outside Production: no test may reach Garmin, whatever it does with the auth client.
		builder.UseSetting("Garmin:BaseUrls:Sso", "https://unused.invalid");
		builder.UseSetting("Garmin:BaseUrls:DiAuth", "https://unused.invalid");
		builder.UseSetting("Garmin:BaseUrls:ConnectApi", "https://unused.invalid");

		// Quiet test output: warnings and errors only.
		builder.UseSetting("Logging:LogLevel:Default", "Warning");

		// Each new key logs "No XML encryptor configured" at Warning; production keeps that, tests stay quiet.
		builder.UseSetting("Logging:LogLevel:Microsoft.AspNetCore.DataProtection", "Error");

		builder.ConfigureTestServices(services =>
		{
			if (_connectionString is null && !_unreachableDatabase)
			{
				ReplaceWithInMemory<AutonomicsDbContext>(services, _databaseName);
			}

			if (_blobConnectionString is null && !_unreachableDatabase)
			{
				ReplaceWithInMemory<BlobDbContext>(services, _databaseName + "-blobs");
			}

			if (_timeProvider is not null)
			{
				services.RemoveAll<TimeProvider>();
				services.AddSingleton(_timeProvider);
			}

			if (_withoutDatabase)
			{
				// What AddAutonomicsStorage, AddAutonomicsProjections and AddAutonomicsReadModels leave out when no connection string is configured.
				services.RemoveAll<IDbContextFactory<AutonomicsDbContext>>();
				services.RemoveAll<ISettingsStore>();
				services.RemoveAll<IRollupStore>();
				services.RemoveAll<IWellnessStore>();
				services.RemoveAll<IRunComparisonStore>();
				services.RemoveAll<IStrengthStore>();
				services.RemoveAll<IActivityStore>();
				services.RemoveAll<IDayTagStore>();
				services.RemoveAll<IActivityWorkoutOverrideStore>();
				services.RemoveAll<IGarminAuthStore>();
				services.RemoveAll<IGarminSession>();
				services.RemoveAll<IGarminConnectClient>();
				services.RemoveAll<IGarminRawStore>();
				services.RemoveAll<ISyncRunStore>();
				services.RemoveAll<ISyncService>();
				services.RemoveAll<ThrottleService>();
				services.RemoveAll<BodyGoalService>();
				services.RemoveAll<ExportService>();
				services.RemoveAll<ReprocessService>();
				services.RemoveAll<FitIndexUploadService>();
				services.RemoveAll<IProjection>();
			}

			// Hosted services are dropped, except the one that holds the host open until a sync run has recorded its end.
			var shutdownGuard = services.Where(d => d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(SyncShutdownService) && !_withoutDatabase).ToList();
			services.RemoveAll<IHostedService>();
			foreach (var descriptor in shutdownGuard)
			{
				services.Add(descriptor);
			}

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
