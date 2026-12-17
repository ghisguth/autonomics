using System;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

namespace Autonomics.Storage;

/// <summary>
/// Registers the storage layer: one <see cref="NpgsqlDataSource"/> per database shared by EF Core and raw Npgsql, the
/// context factories, the stores and the database probe.
/// </summary>
public static class StorageServiceCollectionExtensions
{
	/// <summary>The configuration key of the main database connection string.</summary>
	public const string MainConnectionName = "Postgres";

	/// <summary>The configuration key of the blob database connection string.</summary>
	public const string BlobsConnectionName = "PostgresBlobs";

	/// <summary>The Data Protection application name: a new name orphans every protected payload, so it never changes.</summary>
	public const string DataProtectionApplicationName = "Autonomics";

	/// <summary>The blob pool's connection ceiling: blobs are read a handful at a time (LetUsCook AUDIT R-11).</summary>
	public const int BlobPoolMaxSize = 20;

	/// <summary>
	/// Returns <c>ConnectionStrings:{name}</c>, falling back to the environment variable used by tools and local runs.
	/// </summary>
	/// <param name="configuration">The configuration.</param>
	/// <param name="name">The connection string name.</param>
	/// <param name="environmentVariable">The fallback environment variable.</param>
	/// <returns>The connection string, or <see langword="null"/> when neither is set.</returns>
	public static string? ResolveConnectionString(IConfiguration configuration, string name, string environmentVariable)
	{
		ArgumentNullException.ThrowIfNull(configuration);
		var value = configuration.GetConnectionString(name);
		if (string.IsNullOrWhiteSpace(value))
		{
			value = Environment.GetEnvironmentVariable(environmentVariable);
		}

		return string.IsNullOrWhiteSpace(value) ? null : value;
	}

	/// <summary>Registers the storage layer for the configured databases; an unset database is simply left out.</summary>
	/// <param name="services">The service collection.</param>
	/// <param name="configuration">The configuration holding the connection strings.</param>
	/// <returns>The same <paramref name="services"/> for chaining.</returns>
	public static IServiceCollection AddAutonomicsStorage(this IServiceCollection services, IConfiguration configuration)
	{
		ArgumentNullException.ThrowIfNull(services);

		ArgumentNullException.ThrowIfNull(configuration);
		services.AddOptions<SyncSourceOptions>().Bind(configuration.GetSection(SyncSourceOptions.Section));
		var main = ResolveConnectionString(configuration, MainConnectionName, "AUTONOMICS_POSTGRES");
		var blobs = ResolveConnectionString(configuration, BlobsConnectionName, "AUTONOMICS_POSTGRES_BLOBS");

		if (main is not null)
		{
			// Built by a factory so the container owns it and disposes its pool with the host.
			services.AddSingleton(_ => new NpgsqlDataSourceBuilder(main).Build());
			services.AddDbContextFactory<AutonomicsDbContext>((sp, options) => options.UseNpgsql(sp.GetRequiredService<NpgsqlDataSource>()));
			services.AddSingleton<ISyncRunStore, SyncRunStore>();
			services.AddSingleton<IGarminRawStore, GarminRawStore>();
			services.AddSingleton<ISettingsStore, SettingsStore>();
			services.AddSingleton<IGarminAuthStore, GarminAuthStore>();
			services.AddSingleton<IRollupStore, RollupStore>();
			services.AddSingleton<IWellnessStore, WellnessStore>();
			services.AddSingleton<IRunComparisonStore, RunComparisonStore>();
			services.AddSingleton<IStrengthStore, StrengthStore>();
			services.AddSingleton<IActivityStore, ActivityStore>();
			services.AddSingleton<IDayTagStore, DayTagStore>();
			services.AddSingleton<IActivityWorkoutOverrideStore, ActivityWorkoutOverrideStore>();
			services.AddDataProtection()
				.SetApplicationName(DataProtectionApplicationName)
				.PersistKeysToDbContext<AutonomicsDbContext>();
		}

		if (blobs is not null)
		{
			var blobBuilder = new NpgsqlConnectionStringBuilder(blobs);
			if (!blobs.Contains("Maximum Pool Size", StringComparison.OrdinalIgnoreCase)
				&& !blobs.Contains("MaxPoolSize", StringComparison.OrdinalIgnoreCase))
			{
				blobBuilder.MaxPoolSize = BlobPoolMaxSize;
			}

			services.AddDbContextFactory<BlobDbContext>(options => options.UseNpgsql(blobBuilder.ConnectionString));
			services.AddSingleton<IActivityFitBlobStore, ActivityFitBlobStore>();
		}

		services.AddSingleton<IDatabaseProbe>(sp => new DatabaseProbe(
			sp.GetService<IDbContextFactory<AutonomicsDbContext>>(),
			sp.GetService<IDbContextFactory<BlobDbContext>>()));
		services.AddSingleton(TimeProvider.System);
		return services;
	}
}
