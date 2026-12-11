using Autonomics.Garmin.Auth;
using Autonomics.Garmin.Connect;
using Autonomics.Projections;
using Autonomics.Storage;
using Autonomics.Sync;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using NSubstitute;

using Shouldly;

using Xunit;

namespace Autonomics.Tests.Sync;

public sealed class SyncRegistrationTests
{
	[Fact]
	public void SyncServiceShouldBeOneInstance()
	{
		// Arrange
		var services = new ServiceCollection();
		services.AddAutonomicsSync(Configure(("ConnectionStrings:Postgres", "Host=unused.invalid"), ("ConnectionStrings:PostgresBlobs", "Host=unused.invalid"), ("Sync:RequestDelay", "00:00:02")));
		services.AddLogging();
		services.AddSingleton(Substitute.For<IGarminConnectClient>());
		services.AddSingleton(Substitute.For<IGarminSession>());
		services.AddSingleton(Substitute.For<ISyncRunStore>());
		services.AddSingleton(Substitute.For<IGarminRawStore>());
		services.AddSingleton(Substitute.For<IActivityFitBlobStore>());
		services.AddSingleton(Substitute.For<IHostApplicationLifetime>());
		services.AddSingleton(TimeProvider.System);
		services.AddSingleton(new Autonomics.ReadModels.LocalCalendar("America/Los_Angeles"));
		services.AddSingleton(new ReprocessService(Substitute.For<Microsoft.EntityFrameworkCore.IDbContextFactory<AutonomicsDbContext>>(), TimeProvider.System, []));
		using var provider = services.BuildServiceProvider();

		// Act
		var first = provider.GetRequiredService<ISyncService>();
		var second = provider.GetRequiredService<ISyncService>();
		var hosted = provider.GetServices<IHostedService>().OfType<SyncShutdownService>().Single();

		// Assert
		second.ShouldBeSameAs(first);
		first.ShouldBeSameAs(provider.GetRequiredService<SyncService>());
		services.Count(d => d.ServiceType == typeof(SyncService)).ShouldBe(1);
		hosted.ShouldNotBeNull();
		provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<SyncOptions>>().Value.RequestDelay.ShouldBe(TimeSpan.FromSeconds(2));
	}

	[Fact]
	public void SyncOptionsShouldDefaultToOneSecond()
	{
		// Arrange / Act
		var options = new SyncOptions();

		// Assert
		options.RequestDelay.ShouldBe(TimeSpan.FromSeconds(1));
	}

	[Theory]
	[InlineData(0)]
	[InlineData(-1)]
	public void SyncOptionsShouldRefuseFewerThanOneOutage(int outages)
	{
		// Arrange
		var validator = new SyncOptionsValidator();

		// Act
		var result = validator.Validate(null, new SyncOptions { MaxConsecutiveOutages = outages });

		// Assert
		result.Failed.ShouldBeTrue();
		result.FailureMessage.ShouldContain("Sync:MaxConsecutiveOutages");
	}

	[Fact]
	public async Task AppStartShouldRefuseFewerThanOneOutageAsync()
	{
		// Arrange
		var services = new ServiceCollection();
		services.AddAutonomicsSync(Configure(("Sync:MaxConsecutiveOutages", "0")));
		services.AddSingleton(Substitute.For<IHostEnvironment>());
		using var provider = services.BuildServiceProvider();

		// Act
		var start = async () => await provider.GetRequiredService<Microsoft.Extensions.Options.IAsyncStartupValidator>().ValidateAsync(TestContext.Current.CancellationToken);

		// Assert
		(await start.ShouldThrowAsync<Microsoft.Extensions.Options.OptionsValidationException>()).Message.ShouldContain("Sync:MaxConsecutiveOutages");
	}

	[Fact]
	public void SyncOptionsShouldAllowFiveOutagesByDefault()
	{
		// Arrange
		var options = new SyncOptions();

		// Act
		var result = new SyncOptionsValidator().Validate(null, options);

		// Assert
		options.MaxConsecutiveOutages.ShouldBe(5);
		result.Succeeded.ShouldBeTrue();
	}

	[Fact]
	public void AddAutonomicsSyncShouldRegisterNoServiceWithoutBothDatabases()
	{
		// Arrange
		Assert.SkipWhen(Environment.GetEnvironmentVariable("AUTONOMICS_POSTGRES") is not null || Environment.GetEnvironmentVariable("AUTONOMICS_POSTGRES_BLOBS") is not null, "A database is configured in this environment.");
		var services = new ServiceCollection();

		// Act
		services.AddAutonomicsSync(Configure(("ConnectionStrings:Postgres", "Host=unused.invalid")));

		// Assert
		services.ShouldNotContain(d => d.ServiceType == typeof(ISyncService));
		services.ShouldNotContain(d => d.ServiceType == typeof(IHostedService));
	}

	private static IConfiguration Configure(params (string Key, string Value)[] values) =>
		new ConfigurationBuilder().AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Key, v.Value))).Build();
}
