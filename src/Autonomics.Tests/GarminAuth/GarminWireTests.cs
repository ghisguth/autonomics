using Autonomics.Garmin;
using Autonomics.Garmin.Auth;
using Autonomics.GarminAuth;
using Autonomics.Models;

using Shouldly;

using Xunit;

namespace Autonomics.Tests.GarminAuth;

/// <summary>The one place where the Garmin session's vocabulary becomes the wire's.</summary>
public sealed class GarminWireTests
{
	[Theory]
	[InlineData(GarminAuthStatus.NotConfigured, GarminConnectionStatus.NotConfigured)]
	[InlineData(GarminAuthStatus.Connected, GarminConnectionStatus.Connected)]
	[InlineData(GarminAuthStatus.Expired, GarminConnectionStatus.Expired)]
	[InlineData(GarminAuthStatus.MfaPending, GarminConnectionStatus.MfaPending)]
	[InlineData(GarminAuthStatus.Failed, GarminConnectionStatus.Failed)]
	public void EveryStatusShouldMapToItsWireStatus(GarminAuthStatus status, GarminConnectionStatus expected)
	{
		// Arrange / Act
		var wire = GarminWire.ToWire(status);

		// Assert
		wire.ShouldBe(expected);
	}

	[Fact]
	public void TheStatusTestsShouldCoverEveryStatus()
	{
		// Arrange / Act
		var mapped = Enum.GetValues<GarminAuthStatus>().Select(GarminWire.ToWire).ToList();

		// Assert
		mapped.ShouldBe(Enum.GetValues<GarminConnectionStatus>(), ignoreOrder: true);
	}

	[Fact]
	public void AnUnknownStatusShouldThrow()
	{
		// Arrange / Act / Assert
		Should.Throw<ArgumentOutOfRangeException>(() => GarminWire.ToWire((GarminAuthStatus)99));
	}

	[Fact]
	public void EveryFailureShouldHaveADistinctProblemTypeAndTitle()
	{
		// Arrange
		var failures = Enum.GetValues<GarminAuthFailure>();

		// Act
		var problems = failures.Select(GarminWire.ProblemFor).Append(GarminWire.NotConfigured).ToList();

		// Assert
		problems.Select(p => p.Type).Distinct().Count().ShouldBe(failures.Length + 1);
		problems.Select(p => p.Title).Distinct().Count().ShouldBe(failures.Length + 1);
		problems.ShouldAllBe(p => p.Type.StartsWith("urn:autonomics:problem:garmin-", StringComparison.Ordinal));
		problems.ShouldAllBe(p => !string.IsNullOrWhiteSpace(p.Title));
	}

	[Theory]
	[InlineData(GarminAuthFailure.InvalidCredentials, 422, "invalid-credentials")]
	[InlineData(GarminAuthFailure.MfaRejected, 422, "mfa-rejected")]
	[InlineData(GarminAuthFailure.MfaExpired, 410, "mfa-expired")]
	[InlineData(GarminAuthFailure.RateLimited, 429, "rate-limited")]
	[InlineData(GarminAuthFailure.Blocked, 502, "blocked")]
	[InlineData(GarminAuthFailure.Outage, 502, "outage")]
	[InlineData(GarminAuthFailure.Rejected, 502, "rejected")]
	[InlineData(GarminAuthFailure.Unexpected, 502, "unexpected")]
	[InlineData(GarminAuthFailure.AlreadyConnected, 409, "already-connected")]
	public void EveryFailureShouldMapToItsStatusCodeAndType(GarminAuthFailure failure, int statusCode, string suffix)
	{
		// Arrange / Act
		var problem = GarminWire.ProblemFor(failure);

		// Assert
		problem.StatusCode.ShouldBe(statusCode);
		problem.Type.ShouldBe("urn:autonomics:problem:garmin-" + suffix);
	}

	[Fact]
	public void NotConfiguredShouldBeA409()
	{
		// Arrange / Act
		var problem = GarminWire.NotConfigured;

		// Assert
		problem.StatusCode.ShouldBe(409);
		problem.Type.ShouldBe("urn:autonomics:problem:garmin-not-configured");
	}

	[Fact]
	public void AnUnknownFailureShouldThrow()
	{
		// Arrange / Act / Assert
		Should.Throw<ArgumentOutOfRangeException>(() => GarminWire.ProblemFor((GarminAuthFailure)99));
	}
}
