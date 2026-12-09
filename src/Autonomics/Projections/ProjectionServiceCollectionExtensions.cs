using Autonomics.Storage;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Autonomics.Projections;

/// <summary>Registers the projections and the reprocess service.</summary>
public static class ProjectionServiceCollectionExtensions
{
	/// <summary>
	/// Registers every projection and <see cref="ReprocessService"/> when the main database is configured; without it
	/// nothing is registered and <c>POST /api/reprocess</c> answers 503, as the settings and sync routes do.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <param name="configuration">The configuration holding the connection strings.</param>
	/// <returns>The same <paramref name="services"/> for chaining.</returns>
	public static IServiceCollection AddAutonomicsProjections(this IServiceCollection services, IConfiguration configuration)
	{
		System.ArgumentNullException.ThrowIfNull(services);
		if (StorageServiceCollectionExtensions.ResolveConnectionString(configuration, StorageServiceCollectionExtensions.MainConnectionName, "AUTONOMICS_POSTGRES") is not null)
		{
			services.AddSingleton<IProjection, DailyWellnessProjection>();
			services.AddSingleton<IProjection, BodyMeasurementProjection>();
			services.AddSingleton<IProjection, ActivityProjection>();
			services.AddSingleton<ReprocessService>();
			services.AddSingleton<FitIndexUploadService>();
		}

		return services;
	}
}
