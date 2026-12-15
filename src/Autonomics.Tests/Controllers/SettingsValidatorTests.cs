using Autonomics.Controllers;
using Autonomics.Models;

using Shouldly;

using Xunit;

namespace Autonomics.Tests.Controllers;

public sealed class SettingsValidatorTests
{
	[Theory]
	[InlineData(0.0, 80.0, 55.0, "targets.weightMinKg", "Must be above 0 and at most 1000.")]
	[InlineData(-70.0, 80.0, 55.0, "targets.weightMinKg", "Must be above 0 and at most 1000.")]
	[InlineData(1e30, null, null, "targets.weightMinKg", "Must be above 0 and at most 1000.")]
	[InlineData(null, 0.0, null, "targets.weightMaxKg", "Must be above 0 and at most 1000.")]
	[InlineData(null, -80.0, null, "targets.weightMaxKg", "Must be above 0 and at most 1000.")]
	[InlineData(70.0, 1001.0, 55.0, "targets.weightMaxKg", "Must be above 0 and at most 1000.")]
	[InlineData(70.0, 80.0, 0.0, "targets.leanMassFloorKg", "Must be above 0 and at most 1000.")]
	[InlineData(70.0, 80.0, -55.0, "targets.leanMassFloorKg", "Must be above 0 and at most 1000.")]
	[InlineData(70.0, 80.0, 70.0, "targets.leanMassFloorKg", "Must be below the weight band.")]
	[InlineData(70.0, 80.0, 75.0, "targets.leanMassFloorKg", "Must be below the weight band.")]
	[InlineData(null, 80.0, 80.0, "targets.leanMassFloorKg", "Must be below the weight band.")]
	[InlineData(70.0, null, 72.0, "targets.leanMassFloorKg", "Must be below the weight band.")]
	public void ValidateShouldRejectANonPositiveOrHugeTargetOrALeanFloorNotBelowTheBand(double? min, double? max, double? floor, string field, string message)
	{
		// Act
		var errors = SettingsValidator.Validate(Settings(min, max, floor));

		// Assert
		errors.Keys.ShouldBe([field]);
		errors[field].ShouldBe([message]);
	}

	// passes-at-base: targets that are null, in range and in order were valid before and stay valid
	[Theory]
	[InlineData(null, null, null)]
	[InlineData(70.0, 80.0, 55.0)]
	[InlineData(70.0, 70.0, 69.9)]
	[InlineData(null, 80.0, 79.9)]
	[InlineData(70.0, null, 69.9)]
	[InlineData(1000.0, 1000.0, 999.0)]
	[InlineData(0.1, 0.2, null)]
	public void ValidateShouldAcceptNullOrInRangeTargetsInOrder(double? min, double? max, double? floor)
	{
		// Act
		var errors = SettingsValidator.Validate(Settings(min, max, floor));

		// Assert
		errors.ShouldBeEmpty();
	}

	private static SettingsDto Settings(double? min, double? max, double? floor) => new()
	{
		Targets = new TargetSettings { WeightMinKg = min, WeightMaxKg = max, LeanMassFloorKg = floor },
	};
}
