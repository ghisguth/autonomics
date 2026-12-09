using Autonomics.Models;

using Shouldly;

using Xunit;

namespace Autonomics.Analytics.Tests;

public sealed class ReadinessThrottleTests
{
	[Theory]
	[InlineData(61.0, 57.0, null, true)]
	[InlineData(61.0, null, null, false)]
	[InlineData(null, null, null, false)]
	public void HasEnoughDataShouldRequireTwoSignalsByDefault(double? hrv, double? sleep, double? readiness, bool expected)
	{
		// Arrange
		var throttle = new ReadinessThrottle(new ThrottleSettings());
		var inputs = new ThrottleInputs { HrvSevenDayAverageMs = hrv, SleepScoreThreeDayAverage = sleep, ReadinessThreeDayAverage = readiness };

		// Act
		var enough = throttle.HasEnoughData(inputs);

		// Assert
		enough.ShouldBe(expected);
	}

	[Fact]
	public void EvaluateWithoutSignalsShouldBeUnknown()
	{
		// Arrange
		var throttle = new ReadinessThrottle(new ThrottleSettings());

		// Act
		var condition = throttle.Evaluate(new ThrottleInputs());

		// Assert
		condition.ShouldBe(ThrottleCondition.Unknown);
	}

	[Fact]
	public void EvaluateShouldRejectMissingInputs()
	{
		// Arrange
		var throttle = new ReadinessThrottle(new ThrottleSettings());

		// Act / Assert
		Should.Throw<ArgumentNullException>(() => throttle.Evaluate(null!));
	}
}
