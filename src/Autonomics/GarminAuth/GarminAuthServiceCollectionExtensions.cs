using System;

using Autonomics.Garmin.Auth;
using Autonomics.Garmin.Connect;
using Autonomics.Options;
using Autonomics.Storage;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Autonomics.GarminAuth;

/// <summary>Registers the Garmin auth client and the session service.</summary>
public static class GarminAuthServiceCollectionExtensions
{
	/// <summary>
	/// Registers the options, the base URLs and the one <see cref="IGarminAuthClient"/> (a singleton, so the container
	/// disposes it and the MFA challenge it parks survives from the login request to the verify request), and, when the
	/// main database is configured, the <see cref="IGarminSession"/> and the one <see cref="IGarminConnectClient"/>.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <param name="configuration">The configuration holding <c>Garmin:Email</c>, <c>Garmin:BaseUrls</c> and the connection strings.</param>
	/// <returns>The same <paramref name="services"/> for chaining.</returns>
	public static IServiceCollection AddAutonomicsGarminAuth(this IServiceCollection services, IConfiguration configuration)
	{
		ArgumentNullException.ThrowIfNull(services);
		ArgumentNullException.ThrowIfNull(configuration);
		services.Configure<GarminOptions>(configuration.GetSection(GarminOptions.Section));
		services.AddSingleton(_ => configuration.GetSection(GarminBaseUrls.Section).Get<GarminBaseUrls>() ?? new GarminBaseUrls());

		// A factory, so the container owns the client and disposes it (and every parked MFA handler) at shutdown.
		services.AddSingleton<IGarminAuthClient>(sp => new GarminAuthClient(sp.GetRequiredService<GarminBaseUrls>(), () => GarminHttpHandlerFactory.Create(), sp.GetRequiredService<TimeProvider>()));
		if (StorageServiceCollectionExtensions.ResolveConnectionString(configuration, StorageServiceCollectionExtensions.MainConnectionName, "AUTONOMICS_POSTGRES") is not null)
		{
			services.AddSingleton<IGarminSession, GarminSessionService>();

			// A factory, so the container owns the client and disposes it and its handler at shutdown.
			services.AddSingleton<IGarminConnectClient>(sp => new GarminConnectClient(sp.GetRequiredService<GarminBaseUrls>(), GarminHttpHandlerFactory.CreateConnect(), sp.GetRequiredService<IGarminSession>(), sp.GetRequiredService<TimeProvider>()));
		}

		return services;
	}
}
