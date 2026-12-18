using Autonomics.Analytics.Hypotheses;
using Autonomics.Controllers;
using Autonomics.Models;

using Shouldly;

using Xunit;

namespace Autonomics.Tests.Controllers;

/// <summary>
/// Pins <see cref="HypothesesController.Map(HypothesisReport)"/>: the fit statistics rounded away from zero
/// (r 3, coefficient and standard error 5, t 3, R² 4), the p values unrounded, every nullable null without a fit
/// with the failure kept.
/// </summary>
public sealed class HypothesesControllerTests
{
	[Fact]
	public void MapShouldRoundTheGoldenH1FitAwayFromZeroAndKeepTheRawPUnrounded()
	{
		// Arrange
		var report = Report([Result(Fit(0, 15, 15, 0.12216944435630976, 6.66666666666679, 15.985590219012762, 0.41704225964316693, 0.6766474974628789, 0.014925373134329956))]);

		// Act
		var response = HypothesesController.Map(report);

		// Assert
		var test = response.Tests[0];
		test.Key.ShouldBe("H1");
		test.Predictor.ShouldBe(HypothesisSeries.LeanRatioChange);
		test.Outcome.ShouldBe(HypothesisSeries.Vo2MaxChange);
		test.LagWeeks.ShouldBe(0);
		test.N.ShouldBe(15);
		test.EffectiveN.ShouldBe(15);
		test.WindowStart.ShouldBe(new DateOnly(2026, 1, 12));
		test.WindowEnd.ShouldBe(new DateOnly(2026, 9, 21));
		test.PearsonR.ShouldBe(0.122);
		test.Coefficient.ShouldBe(6.66667);
		test.StandardError.ShouldBe(15.98559);
		test.TStatistic.ShouldBe(0.417);
		test.PRaw.ShouldBe(0.6766474974628789);
		test.RSquared.ShouldBe(0.0149);
		test.Failure.ShouldBe(HypothesisFitFailure.None);
		test.PAdjusted.ShouldBe(0.6766474974628789);
		test.Verdict.ShouldBe(HypothesisVerdict.NoEffect);
		test.SignAsExpected.ShouldBe(true);
		response.Weeks.ShouldBe(20);
		response.FirstWeek.ShouldBe(new DateOnly(2026, 1, 5));
		response.LastWeek.ShouldBe(new DateOnly(2026, 5, 18));
	}

	[Fact]
	public void MapShouldRoundExactMidpointsAwayFromZero()
	{
		// Arrange
		var report = Report([Result(Fit(0, 15, 15, 0.0625, 0.015625, 0.015625, 0.0625, 0.5, 0.03125))]);

		// Act
		var response = HypothesesController.Map(report);

		// Assert
		var test = response.Tests[0];
		test.PearsonR.ShouldBe(0.063);
		test.Coefficient.ShouldBe(0.01563);
		test.StandardError.ShouldBe(0.01563);
		test.TStatistic.ShouldBe(0.063);
		test.RSquared.ShouldBe(0.0313);
	}

	[Fact]
	public void MapShouldKeepTheFailureAndNullEveryValueWithoutAFit()
	{
		// Arrange — an unfit test; the fit carries the lag and counts it kept before failing.
		var definition = new HypothesisDefinition("H4", HypothesisSeries.LoadAerobicHigh, HypothesisSeries.Vo2MaxChange, 1, 1);
		var fit = new HypothesisFit(3, 0, 0, null, null, null, null, null, null, null, null, HypothesisFitFailure.InsufficientData);
		var result = new HypothesisResult(definition, fit, null, HypothesisVerdict.InsufficientData, null);
		var report = new HypothesisReport(2, new DateOnly(2026, 1, 5), new DateOnly(2026, 1, 12), 0, [result], []);

		// Act
		var response = HypothesesController.Map(report);

		// Assert
		var test = response.Tests[0];
		test.Key.ShouldBe("H4");
		test.Predictor.ShouldBe(HypothesisSeries.LoadAerobicHigh);
		test.Outcome.ShouldBe(HypothesisSeries.Vo2MaxChange);
		test.LagWeeks.ShouldBe(3);
		test.N.ShouldBe(0);
		test.EffectiveN.ShouldBe(0);
		test.WindowStart.ShouldBeNull();
		test.WindowEnd.ShouldBeNull();
		test.PearsonR.ShouldBeNull();
		test.Coefficient.ShouldBeNull();
		test.StandardError.ShouldBeNull();
		test.TStatistic.ShouldBeNull();
		test.PRaw.ShouldBeNull();
		test.RSquared.ShouldBeNull();
		test.Failure.ShouldBe(HypothesisFitFailure.InsufficientData);
		test.PAdjusted.ShouldBeNull();
		test.Verdict.ShouldBe(HypothesisVerdict.InsufficientData);
		test.SignAsExpected.ShouldBeNull();
		response.FamilySize.ShouldBe(0);
	}

	private static HypothesisReport Report(IReadOnlyList<HypothesisResult> tests) =>
		new(20, new DateOnly(2026, 1, 5), new DateOnly(2026, 5, 18), tests.Count, tests, []);

	private static HypothesisResult Result(HypothesisFit fit) =>
		new(
			new HypothesisDefinition("H1", HypothesisSeries.LeanRatioChange, HypothesisSeries.Vo2MaxChange, 0, 1),
			fit,
			fit.PRaw,
			fit.Failure == HypothesisFitFailure.None ? HypothesisVerdict.NoEffect : HypothesisVerdict.InsufficientData,
			fit.Failure == HypothesisFitFailure.None);

	private static HypothesisFit Fit(int lag, int n, int effectiveN, double? pearsonR, double? coefficient, double? standardError, double? tStatistic, double? pRaw, double? rSquared) =>
		new(lag, n, effectiveN, new DateOnly(2026, 1, 12), new DateOnly(2026, 9, 21), pearsonR, coefficient, standardError, tStatistic, pRaw, rSquared, HypothesisFitFailure.None);
}
