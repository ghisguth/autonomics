using System;

using Autonomics.Console;
using Autonomics.Seeder.Commands;
using Autonomics.Seeder.Options;
using Autonomics.Seeder.Seeding;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Autonomics.Seeder.HostedServices;

/// <summary>Builds the seeder's host: the one composition root that Program.cs and the component tests share.</summary>
public static class SeederHostBuilderFactory
{
	/// <summary>Creates the host builder for the given command line.</summary>
	/// <param name="args">The command line.</param>
	/// <returns>The builder.</returns>
	public static HostApplicationBuilder Create(string[] args)
	{
		var builder = Host.CreateApplicationBuilder(args);

		builder.Configuration.AddInMemoryCollection(CommandLineArgumentParser.Parse(args));
		builder.Services.Configure<SeederOptions>(builder.Configuration.GetSection(SeederOptions.SectionName));

		var debug = Array.Exists(args, a => a.Equals("--debug", StringComparison.OrdinalIgnoreCase) || a.Equals("--verbose", StringComparison.OrdinalIgnoreCase));
		builder.Logging.ClearProviders();
		builder.Logging.AddConsole();
		builder.Logging.SetMinimumLevel(debug ? LogLevel.Debug : LogLevel.Error);
		builder.Logging.AddFilter("Microsoft", LogLevel.Warning);

		builder.Services.AddSingleton<IRichConsole, RichConsole>();
		builder.Services.AddSingleton(TimeProvider.System);

		builder.Services.AddSingleton<ISeederCommand>(sp => new SeedCommand(
			"seed",
			[new DailyPayloadTable(), new ActivityTable(), new ProfilePayloadTable(), new FitIndexTable(), new AppSettingsTable(), new HrZoneProfileTable(), new ActivityWorkoutOverrideTable(), new DayTagTable()],
			sp.GetRequiredService<IRichConsole>(),
			sp.GetRequiredService<IOptions<SeederOptions>>(),
			sp.GetRequiredService<TimeProvider>()));
		builder.Services.AddSingleton<ISeederCommand>(sp => new SeedCommand(
			"blobs-seed",
			[new ActivityFitBlobSeedTable()],
			sp.GetRequiredService<IRichConsole>(),
			sp.GetRequiredService<IOptions<SeederOptions>>(),
			sp.GetRequiredService<TimeProvider>()));
		builder.Services.AddSingleton<ISeederCommand>(sp => new SyncCommand(
			"sync",
			[new DailySyncTable(), new ActivitySyncTable(), new ProfileSyncTable(), new FitIndexSyncTable(), new AppSettingsSyncTable(), new HrZoneProfileSyncTable(), new ActivityWorkoutOverrideSyncTable(), new DayTagSyncTable()],
			sp.GetRequiredService<IRichConsole>(),
			sp.GetRequiredService<IOptions<SeederOptions>>()));
		builder.Services.AddSingleton<ISeederCommand>(sp => new SyncCommand(
			"blobs-sync",
			[new ActivityFitBlobSyncTable()],
			sp.GetRequiredService<IRichConsole>(),
			sp.GetRequiredService<IOptions<SeederOptions>>()));
		builder.Services.AddSingleton<ISeederCommand>(sp => new MockCleanCommand(
			sp.GetRequiredService<IRichConsole>(),
			sp.GetRequiredService<IOptions<SeederOptions>>()));

		builder.Services.AddSingleton<SeederHostedService>();
		builder.Services.AddHostedService(sp => sp.GetRequiredService<SeederHostedService>());

		return builder;
	}
}
