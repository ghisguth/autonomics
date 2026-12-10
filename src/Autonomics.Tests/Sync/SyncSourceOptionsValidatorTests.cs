using Autonomics.Storage;
using Autonomics.Sync;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

using Xunit;

namespace Autonomics.Tests.Sync;

public sealed class SyncSourceOptionsValidatorTests
{
	[Theory]
	[InlineData("Production", "mock")]
	[InlineData("Staging", "mock")]
	[InlineData("Development", "sync")]
	[InlineData("Development", "other")]
	[InlineData("Production", "")]
	public void ValidatorShouldRefuseASourceThatDoesNotMatchTheEnvironment(string environment, string source)
	{
		// Arrange / Act
		var result = Validate(environment, source);

		// Assert
		result.Failed.ShouldBeTrue();
		result.Failures.ShouldHaveSingleItem().ShouldContain("Sync:Source");
	}

	[Theory]
	[InlineData("Production", "sync")]
	[InlineData("Staging", "sync")]
	[InlineData("Development", "mock")]
	public void ValidatorShouldAcceptTheSourceOfTheEnvironment(string environment, string source)
	{
		// Arrange / Act
		var result = Validate(environment, source);

		// Assert
		result.Succeeded.ShouldBeTrue();
	}

	[Fact]
	public void SourceShouldDefaultToTheRealSync()
	{
		// Arrange / Act
		var options = new SyncSourceOptions();

		// Assert
		options.Source.ShouldBe("sync");
	}

	[Fact]
	public void DevelopmentSettingsShouldSelectTheMockSource()
	{
		// Arrange
		var configuration = new ConfigurationBuilder().AddJsonFile(Path.Combine(FindRepoRoot(), "src/Autonomics/appsettings.Development.json"), optional: false).Build();

		// Act
		var source = configuration.GetSection(SyncSourceOptions.Section).Get<SyncSourceOptions>();

		// Assert
		source.ShouldNotBeNull().Source.ShouldBe("mock");
	}

	private static ValidateOptionsResult Validate(string environment, string source)
	{
		var host = Substitute.For<IHostEnvironment>();
		host.EnvironmentName.Returns(environment);
		return new SyncSourceOptionsValidator(host).Validate(null, new SyncSourceOptions { Source = source });
	}

	private static string FindRepoRoot()
	{
		var dir = new DirectoryInfo(AppContext.BaseDirectory);
		while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Autonomics.slnx")))
		{
			dir = dir.Parent;
		}

		return dir?.FullName ?? throw new InvalidOperationException("Could not locate repository root containing Autonomics.slnx.");
	}
}
