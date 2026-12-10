using Autonomics.Storage;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Autonomics.Sync;

/// <summary>Registers the sync service.</summary>
public static class SyncServiceCollectionExtensions
{
	/// <summary>
	/// Registers the sync options and the one <see cref="ISyncService"/> when both databases are configured (it needs the raw store, the blob
	/// store and the projections); without them nothing is registered.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <param name="configuration">The configuration holding <c>Sync:RequestDelay</c> and the connection strings.</param>
	/// <returns>The same <paramref name="services"/> for chaining.</returns>
	public static IServiceCollection AddAutonomicsSync(this IServiceCollection services, IConfiguration configuration)
	{
		System.ArgumentNullException.ThrowIfNull(services);
		System.ArgumentNullException.ThrowIfNull(configuration);
		services.Configure<SyncOptions>(configuration.GetSection(SyncOptions.Section));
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
