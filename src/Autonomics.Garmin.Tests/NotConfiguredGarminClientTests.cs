using Shouldly;

using Xunit;

namespace Autonomics.Garmin.Tests;

public sealed class NotConfiguredGarminClientTests
{
	[Fact]
	public async Task GetAuthStatusShouldReportNotConfiguredAsync()
	{
		// Arrange
		var client = new NotConfiguredGarminClient();

		// Act
		var status = await client.GetAuthStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		status.ShouldBe(GarminAuthStatus.NotConfigured);
	}
}
