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
		body.Today.ShouldBe(new DateOnly(2026, 12, 8));
		body.NextScheduledSyncAt.ShouldBe(new DateTimeOffset(2026, 12, 8, 14, 0, 0, TimeSpan.Zero));
	}

	[Fact]
	public async Task GetShouldReportTheWatchDayWhenGarminHoldsTomorrowAsync()
	{
		// Arrange: 06:30 UTC on the 16th is 22:30 on the 15th in Los Angeles; Garmin holds the 16th.
		var probe = Substitute.For<IDatabaseProbe>();
		probe.MainAsync(Arg.Any<CancellationToken>()).Returns(DependencyStatus.Reachable);
		probe.BlobsAsync(Arg.Any<CancellationToken>()).Returns(DependencyStatus.Unreachable);
		var environment = Substitute.For<IHostEnvironment>();
		environment.EnvironmentName.Returns("Production");
		var now = new DateTimeOffset(2026, 12, 16, 6, 30, 0, TimeSpan.Zero);
		var raw = Substitute.For<IGarminRawStore>();
		raw.GetNewestDailyDateAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult<DateOnly?>(new DateOnly(2026, 12, 16)));
		var controller = new StatusController(probe, environment, new FakeTimeProvider(now), new LocalCalendar("America/Los_Angeles"), raw);

		// Act
		var result = await controller.GetAsync(TestContext.Current.CancellationToken);

		// Assert
		var body = result.Result.ShouldBeOfType<OkObjectResult>().Value.ShouldBeOfType<StatusResponse>();
		body.Today.ShouldBe(new DateOnly(2026, 12, 16));
	}

	[Fact]
	public async Task GetShouldNotReadTheNewestDayWhenTheDatabaseIsUnreachableAsync()
	{
		// Arrange
		var probe = Substitute.For<IDatabaseProbe>();
		probe.MainAsync(Arg.Any<CancellationToken>()).Returns(DependencyStatus.Unreachable);
		probe.BlobsAsync(Arg.Any<CancellationToken>()).Returns(DependencyStatus.Unreachable);
		var environment = Substitute.For<IHostEnvironment>();
		environment.EnvironmentName.Returns("Production");
		var now = new DateTimeOffset(2026, 12, 16, 6, 30, 0, TimeSpan.Zero);
		var raw = Substitute.For<IGarminRawStore>();
		var controller = new StatusController(probe, environment, new FakeTimeProvider(now), new LocalCalendar("America/Los_Angeles"), raw);

		// Act
		var result = await controller.GetAsync(TestContext.Current.CancellationToken);

		// Assert
		var body = result.Result.ShouldBeOfType<OkObjectResult>().Value.ShouldBeOfType<StatusResponse>();
		body.Today.ShouldBe(new DateOnly(2026, 12, 15));
		await raw.DidNotReceive().GetNewestDailyDateAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task GetShouldReportTheHomeDayWhenTheNewestDayReadThrowsAsync()
	{
		// Arrange: the newest-day read fails; the status still answers with the home day.
		var probe = Substitute.For<IDatabaseProbe>();
		probe.MainAsync(Arg.Any<CancellationToken>()).Returns(DependencyStatus.Reachable);
		probe.BlobsAsync(Arg.Any<CancellationToken>()).Returns(DependencyStatus.Unreachable);
		var environment = Substitute.For<IHostEnvironment>();
		environment.EnvironmentName.Returns("Production");
		var now = new DateTimeOffset(2026, 12, 16, 6, 30, 0, TimeSpan.Zero);
		var raw = Substitute.For<IGarminRawStore>();
		raw.GetNewestDailyDateAsync(Arg.Any<CancellationToken>()).Returns(Task.FromException<DateOnly?>(new InvalidOperationException("database gone")));
		var controller = new StatusController(probe, environment, new FakeTimeProvider(now), new LocalCalendar("America/Los_Angeles"), raw);

		// Act
		var result = await controller.GetAsync(TestContext.Current.CancellationToken);

		// Assert
		var body = result.Result.ShouldBeOfType<OkObjectResult>().Value.ShouldBeOfType<StatusResponse>();
		body.Today.ShouldBe(new DateOnly(2026, 12, 15));
	}
}
