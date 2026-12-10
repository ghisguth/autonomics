using Autonomics.Storage;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Autonomics.Sync;

/// <summary>Registers the sync service.</summary>
public static class SyncServiceCollectionExtensions
{
	/// <summary>
	/// Registers the sync options and the one <see cref="ISyncService"/> when both databases are configured (it needs the raw store, the blob
	/// store and the projections); without them nothing is registered.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <param name="configuration">The configuration holding <c>Sync:RequestDelay</c>, <c>Sync:MaxConsecutiveOutages</c>, <c>Sync:Source</c> and the connection strings.</param>
	/// <returns>The same <paramref name="services"/> for chaining.</returns>
	public static IServiceCollection AddAutonomicsSync(this IServiceCollection services, IConfiguration configuration)
	{
		System.ArgumentNullException.ThrowIfNull(services);
		System.ArgumentNullException.ThrowIfNull(configuration);
		services.Configure<SyncOptions>(configuration.GetSection(SyncOptions.Section));
		services.AddSingleton<IValidateOptions<SyncOptions>, SyncOptionsValidator>();
		services.AddOptions<SyncOptions>().ValidateOnStart();

		// Bound by the storage layer (the stores write the source). Validated at start, whether or not the sync is registered: a mock source outside Development, or a real one inside it, stops the app before it serves.
		services.AddSingleton<IValidateOptions<SyncSourceOptions>, SyncSourceOptionsValidator>();
		services.AddOptions<SyncSourceOptions>().ValidateOnStart();
		if (StorageServiceCollectionExtensions.ResolveConnectionString(configuration, StorageServiceCollectionExtensions.MainConnectionName, "AUTONOMICS_POSTGRES") is not null
			&& StorageServiceCollectionExtensions.ResolveConnectionString(configuration, StorageServiceCollectionExtensions.BlobsConnectionName, "AUTONOMICS_POSTGRES_BLOBS") is not null)
		{
			services.AddSingleton<SyncService>();
			services.AddSingleton<ISyncService>(sp => sp.GetRequiredService<SyncService>());
			services.AddHostedService<SyncShutdownService>();
		}

		return services;
	}
}
