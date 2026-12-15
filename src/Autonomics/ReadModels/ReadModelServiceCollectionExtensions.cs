using System;

using Autonomics.Options;
using Autonomics.Storage;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Autonomics.ReadModels;

/// <summary>Registers the services that compute answers on read.</summary>
public static class ReadModelServiceCollectionExtensions
{
	/// <summary>
	/// Registers the <see cref="LocalCalendar"/> built from <c>Calendar:TimeZone</c> (required, validated on start), then <see cref="ThrottleService"/>, <see cref="BodyGoalService"/> and <see cref="ExportService"/> when the main database is
	/// configured; without it nothing is registered and the throttle routes answer 503, as the other read routes do.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <param name="configuration">The configuration holding the connection strings.</param>
	/// <returns>The same <paramref name="services"/> for chaining.</returns>
	public static IServiceCollection AddAutonomicsReadModels(this IServiceCollection services, IConfiguration configuration)
	{
		ArgumentNullException.ThrowIfNull(services);
		ArgumentNullException.ThrowIfNull(configuration);
		services.AddOptions<CalendarOptions>().Bind(configuration.GetSection(CalendarOptions.Section)).ValidateOnStart();
		services.AddSingleton<IValidateOptions<CalendarOptions>, CalendarOptionsValidator>();
		services.AddSingleton(sp => new LocalCalendar(sp.GetRequiredService<IOptions<CalendarOptions>>().Value.TimeZone!));
		if (StorageServiceCollectionExtensions.ResolveConnectionString(configuration, StorageServiceCollectionExtensions.MainConnectionName, "AUTONOMICS_POSTGRES") is not null)
		{
			services.AddSingleton<ThrottleService>();
			services.AddSingleton<BodyGoalService>();
			services.AddSingleton<ExportService>();
		}

		return services;
	}
}
