using Autonomics.Controllers;
using Autonomics.Models;
using Autonomics.ReadModels;
using Autonomics.Storage;

using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Shouldly;

using Xunit;

namespace Autonomics.Tests.Controllers;

public sealed class StatusControllerTests
{
	[Fact]
	public async Task GetShouldReportEnvironmentTimeAndBothDatabasesAsync()
	{
		// Arrange
		var probe = Substitute.For<IDatabaseProbe>();
		probe.MainAsync(Arg.Any<CancellationToken>()).Returns(DependencyStatus.Reachable);
		probe.BlobsAsync(Arg.Any<CancellationToken>()).Returns(DependencyStatus.Unreachable);
		var environment = Substitute.For<IHostEnvironment>();
		environment.EnvironmentName.Returns("Production");
		var now = new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);
		var controller = new StatusController(probe, environment, new FakeTimeProvider(now), new LocalCalendar("Europe/Berlin"));

		// Act
		var result = await controller.GetAsync(TestContext.Current.CancellationToken);

		// Assert
		var body = result.Result.ShouldBeOfType<OkObjectResult>().Value.ShouldBeOfType<StatusResponse>();
		body.Application.ShouldBe("Autonomics");
		body.Environment.ShouldBe("Production");
		body.ServerTimeUtc.ShouldBe(now);
		body.Database.ShouldBe(DependencyStatus.Reachable);
		body.BlobDatabase.ShouldBe(DependencyStatus.Unreachable);
		body.Version.ShouldNotBeNullOrWhiteSpace();
		body.Commit.ShouldBe(AppVersion.Commit);
		body.TimeZone.ShouldBe("Europe/Berlin");
		body.NextScheduledSyncAt.ShouldBe(new DateTimeOffset(2026, 12, 8, 14, 0, 0, TimeSpan.Zero));
	}
}
