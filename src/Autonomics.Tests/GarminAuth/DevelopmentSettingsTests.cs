using Microsoft.Extensions.Configuration;

using Shouldly;

using Xunit;

namespace Autonomics.Tests.GarminAuth;

/// <summary>The settings that ship in the image for a developer machine and the local cluster: they log in to MockGarmin only, and never carry a real account.</summary>
public sealed class DevelopmentSettingsTests
{
	[Fact]
	public void TheDevelopmentEmailShouldBeAnExampleDotComAddress()
	{
		// Arrange
		var configuration = Load();

		// Act
		var email = configuration["Garmin:Email"];

		// Assert
		email.ShouldNotBeNullOrWhiteSpace();
		email.ShouldEndWith("@example.com");
	}

	[Fact]
	public void TheDevelopmentSyncShouldPaceItsRequestsForTheMock()
	{
		// Arrange
		var configuration = Load();

		// Act
		var delay = configuration.GetValue<TimeSpan>("Sync:RequestDelay");
		var source = configuration["Sync:Source"];

		// Assert
		delay.ShouldBe(TimeSpan.FromMilliseconds(20));
		source.ShouldBe("mock");
	}

	private static IConfigurationRoot Load()
	{
		var dir = new DirectoryInfo(AppContext.BaseDirectory);
		while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Autonomics.slnx")))
		{
			dir = dir.Parent;
		}

		var root = dir?.FullName ?? throw new InvalidOperationException("Could not locate repository root containing Autonomics.slnx.");
		return new ConfigurationBuilder()
			.AddJsonFile(Path.Combine(root, "src/Autonomics/appsettings.json"), optional: false)
			.AddJsonFile(Path.Combine(root, "src/Autonomics/appsettings.Development.json"), optional: false)
			.Build();
	}
}
