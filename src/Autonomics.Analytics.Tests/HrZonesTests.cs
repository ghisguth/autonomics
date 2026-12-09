using Autonomics.Models;

using Shouldly;

using Xunit;

namespace Autonomics.Analytics.Tests;

public sealed class HrZonesTests
{
	[Theory]
	[InlineData(HrZoneMethod.PercentMax, 190, 50, new[] { 95, 114, 133, 152, 171 })]
	[InlineData(HrZoneMethod.Hrr, 190, 50, new[] { 120, 134, 148, 162, 176 })]
	[InlineData(HrZoneMethod.PercentMax, 175, 50, new[] { 88, 105, 123, 140, 158 })]
	[InlineData(HrZoneMethod.Hrr, 175, 51, new[] { 113, 125, 138, 150, 163 })]
	public void FloorsShouldFollowTheMethodAndRoundMidpointsAwayFromZero(HrZoneMethod method, int max, int resting, int[] expected)
	{
		// Arrange / Act
		var floors = HrZones.Floors(method, max, resting);

		// Assert
		floors.ShouldBe(expected);
	}

	[Fact]
	public void FloorsShouldNotBeDerivedForGarmin()
	{
		// Arrange / Act / Assert
		Should.Throw<ArgumentOutOfRangeException>(() => HrZones.Floors(HrZoneMethod.Garmin, 190, 50));
	}

	[Fact]
	public void InForceShouldPickTheGreatestValidFromOnOrBeforeTheDate()
	{
		// Arrange
		var older = Profile(1, new DateOnly(2017, 1, 1));
		var newer = Profile(2, new DateOnly(2020, 6, 1));
		var profiles = new[] { newer, older };

		// Act / Assert
		HrZones.InForce(profiles, new DateOnly(2020, 6, 1)).ShouldBe(newer);
		HrZones.InForce(profiles, new DateOnly(2020, 5, 31)).ShouldBe(older);
		HrZones.InForce(profiles, new DateOnly(2017, 1, 1)).ShouldBe(older);
		HrZones.InForce(profiles, new DateOnly(2030, 1, 1)).ShouldBe(newer);
	}

	[Fact]
	public void InForceShouldBeNullBeforeTheFirstProfileAndWithoutProfiles()
	{
		// Arrange
		var profiles = new[] { Profile(1, new DateOnly(2017, 1, 1)) };

		// Act / Assert
		HrZones.InForce(profiles, new DateOnly(2016, 12, 31)).ShouldBeNull();
		HrZones.InForce([], new DateOnly(2020, 1, 1)).ShouldBeNull();
	}

	private static HrZoneProfileDto Profile(long id, DateOnly validFrom) => new()
	{
		Id = id,
		ValidFrom = validFrom,
		Method = HrZoneMethod.PercentMax,
		MaxHrBpm = 190,
		RestingHrBpm = 50,
		Z1Floor = 95,
		Z2Floor = 114,
		Z3Floor = 133,
		Z4Floor = 152,
		Z5Floor = 171,
	};
}
