using Autonomics.Controllers;
using Autonomics.Models;
using Autonomics.Storage;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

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

	private static NewHrZoneProfile Profile() => new()
	{
		ValidFrom = new DateOnly(2017, 1, 1),
		Method = HrZoneMethod.PercentMax,
		MaxHrBpm = 190,
		RestingHrBpm = 50,
	};
}
