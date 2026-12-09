using Autonomics.Projections;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using Shouldly;

using Xunit;

namespace Autonomics.Tests.Projections;

public sealed class ProjectionRegistrationTests
{
	[Fact]
	public void AddAutonomicsProjectionsShouldRegisterTheProjectionsWhenTheMainDatabaseIsConfigured()
	{
		// Arrange
		var services = new ServiceCollection();
		var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Postgres"] = "Host=unused.invalid" }).Build();

		// Act
		services.AddAutonomicsProjections(configuration);

		// Assert
		services.ShouldContain(d => d.ServiceType == typeof(IProjection) && d.ImplementationType == typeof(DailyWellnessProjection));
		services.ShouldContain(d => d.ServiceType == typeof(IProjection) && d.ImplementationType == typeof(BodyMeasurementProjection));
		services.ShouldContain(d => d.ServiceType == typeof(IProjection) && d.ImplementationType == typeof(ActivityProjection));
		services.ShouldContain(d => d.ServiceType == typeof(ReprocessService));
		services.ShouldContain(d => d.ServiceType == typeof(FitIndexUploadService));
	}

	[Fact]
	public void AddAutonomicsProjectionsShouldRegisterNothingWithoutAMainDatabase()
	{
		// Arrange
		Assert.SkipWhen(Environment.GetEnvironmentVariable("AUTONOMICS_POSTGRES") is not null, "AUTONOMICS_POSTGRES is set in this environment.");
		var services = new ServiceCollection();
		var configuration = new ConfigurationBuilder().Build();

		// Act
		services.AddAutonomicsProjections(configuration);

		// Assert
		services.ShouldBeEmpty();
	}
}
