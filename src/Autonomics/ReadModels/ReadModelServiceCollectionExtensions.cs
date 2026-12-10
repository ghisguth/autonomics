using System;

using Autonomics.Storage;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Autonomics.ReadModels;

/// <summary>Registers the services that compute answers on read.</summary>
public static class ReadModelServiceCollectionExtensions
{
	/// <summary>
	/// Registers <see cref="ThrottleService"/> and <see cref="ExportService"/> when the main database is configured; without it nothing is registered and the
	/// throttle routes answer 503, as the other read routes do.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <param name="configuration">The configuration holding the connection strings.</param>
	/// <returns>The same <paramref name="services"/> for chaining.</returns>
	public static IServiceCollection AddAutonomicsReadModels(this IServiceCollection services, IConfiguration configuration)
	{
		ArgumentNullException.ThrowIfNull(services);
		if (StorageServiceCollectionExtensions.ResolveConnectionString(configuration, StorageServiceCollectionExtensions.MainConnectionName, "AUTONOMICS_POSTGRES") is not null)
		{
			services.AddSingleton<ThrottleService>();
			services.AddSingleton<ExportService>();
		}

		return services;
	}
}
