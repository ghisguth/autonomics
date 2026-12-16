using Autonomics.Controllers;
using Autonomics.Models;
using Autonomics.Projections;
using Autonomics.Storage;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using NSubstitute;

using Shouldly;

using Xunit;

namespace Autonomics.Tests.Controllers;

public sealed class SettingsControllerTests
{
	[Fact]
	public async Task WriteActionsShouldAnswerUnavailableWhenTheReprocessServiceIsMissingAsync()
	{
		// Arrange: a store without the reprocess service is a half-registered graph; the three writes must answer 503, never run.
		var store = Substitute.For<ISettingsStore>();
		var controller = new SettingsController(store, null);

		// Act
		var put = await controller.PutAsync(new SettingsDto(), TestContext.Current.CancellationToken);
		var post = await controller.PostHrZoneAsync(Profile(), TestContext.Current.CancellationToken);
		var replace = await controller.PutHrZoneAsync("2017-01-01", Profile(), TestContext.Current.CancellationToken);

		// Assert
		put.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status503ServiceUnavailable);
		post.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status503ServiceUnavailable);
		replace.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status503ServiceUnavailable);
	}

	[Fact]
	public async Task DeleteHrZoneShouldReprocessEvenWhenTheRequestDisconnectsAsync()
	{
		// Arrange: the client disconnects right after the delete commits; the range read and the reprocess must survive it.
		using var cts = new CancellationTokenSource();
		var store = Substitute.For<ISettingsStore>();
		store.DeleteHrZoneProfileAsync(Arg.Any<DateOnly>(), Arg.Any<CancellationToken>()).Returns(
			async _ =>
			{
				await cts.CancelAsync();
				return true;
			});
		store.GetHrZoneProfilesAsync(Arg.Any<CancellationToken>()).Returns(
			ci =>
			{
				ci.Arg<CancellationToken>().ThrowIfCancellationRequested();
				return Task.FromResult<IReadOnlyList<HrZoneProfileDto>>([]);
			});
		var factory = Substitute.For<IDbContextFactory<AutonomicsDbContext>>();
		factory.CreateDbContextAsync(Arg.Any<CancellationToken>()).Returns(_ => Task.FromException<AutonomicsDbContext>(new ProjectionIntegrityException("A stored file cannot be projected.")));
		var controller = new SettingsController(store, new ReprocessService(factory, TimeProvider.System, []));

		// Act
		var result = await controller.DeleteHrZoneAsync("2017-01-01", cts.Token);

		// Assert: the reprocess ran directly — the store factory was called and its sentinel failure is the 500 carrying
		// the delete's title — so the disconnect could not skip it.
		await factory.Received(1).CreateDbContextAsync(Arg.Any<CancellationToken>());
		var problem = result.ShouldBeOfType<ObjectResult>();
		problem.StatusCode.ShouldBe(StatusCodes.Status500InternalServerError);
		problem.Value.ShouldBeOfType<ProblemDetails>().Title.ShouldBe("Profile deleted; the reprocess failed.");
	}

	private static NewHrZoneProfile Profile() => new()
	{
		ValidFrom = new DateOnly(2017, 1, 1),
		Method = HrZoneMethod.PercentMax,
		MaxHrBpm = 190,
		RestingHrBpm = 50,
	};
}
