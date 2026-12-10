using Autonomics.Garmin.Auth;

using Shouldly;

using Xunit;

namespace Autonomics.Garmin.Tests;

public sealed class GarminTokenSetTests
{
	private static readonly DateTimeOffset Expiry = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

	[Fact]
	public void NeedsRefreshShouldFlipAtFiveMinutesBeforeExpiry()
	{
		// Arrange
		var tokens = new GarminTokenSet("access", "refresh", "CID", Expiry);
		var boundary = Expiry - GarminTokenSet.RefreshMargin;

		// Assert
		GarminTokenSet.RefreshMargin.ShouldBe(TimeSpan.FromMinutes(5));
		tokens.NeedsRefresh(boundary - TimeSpan.FromSeconds(1)).ShouldBeFalse();
		tokens.NeedsRefresh(boundary).ShouldBeTrue();
		tokens.NeedsRefresh(boundary + TimeSpan.FromSeconds(1)).ShouldBeTrue();
		tokens.NeedsRefresh(Expiry + TimeSpan.FromHours(1)).ShouldBeTrue();
	}

	[Fact]
	public void ToStringShouldHideEveryValue()
	{
		// Arrange
		var tokens = new GarminTokenSet("ACCESS-SENTINEL", "REFRESH-SENTINEL", "CLIENT-SENTINEL", Expiry);

		// Act
		var text = tokens.ToString();

		// Assert
		text.ShouldNotContain("ACCESS-SENTINEL");
		text.ShouldNotContain("REFRESH-SENTINEL");
		text.ShouldNotContain("CLIENT-SENTINEL");
	}
}
