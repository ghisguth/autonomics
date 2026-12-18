using Autonomics.Analytics.Hypotheses;

using Shouldly;

using Xunit;

namespace Autonomics.Analytics.Tests;

/// <summary>
/// The statistics primitives: the fit goldens are one POC run (analyze_hypotheses.py in the POC venv, pandas
/// 3.1.2, numpy 2.5.5, verified 2026-12-14) and the p values are the two-sided Student's t of those t statistics
/// (M4.60, a deliberate departure from the POC's normal approximation), checked against the closed forms for
/// df 1 and 2, the 0.05 quantiles for df 4 and 40, and an independent Python implementation of the same
/// regularized incomplete beta; relative tolerance 1e-9, and an expected 0.0 is asserted exactly.
/// </summary>
public sealed class HypothesisStatisticsTests
{
	private static readonly double[] X = [.. Enumerable.Range(0, 20).Select(i => (double)(i * 7 % 11))];

	private static readonly double[] Y = [.. Enumerable.Range(0, 20).Select(i => 2.0 + (0.5 * (i * 7 % 11)) + (i * 5 % 7 * 0.3))];

	[Theory]
	[InlineData(1.0, 1, 0.49999999999999956)] // Cauchy: 1 − (2/π)·atan|t|, exactly 1/2 at t = 1
	[InlineData(3.0, 1, 0.2048327646991332)]
	[InlineData(2.449489742783178, 2, 0.13397459621556132)] // df 2: 1 − |t|/√(t² + 2)
	[InlineData(2.776445105198001, 4, 0.049999999999989435)] // the 0.05 quantile of df 4
	[InlineData(2.021075383, 40, 0.050000000789298)] // the brief's analytic check: 0.05 to 1.6e-8 relative
	public void TwoSidedPShouldMatchTheStudentTClosedForms(double t, int df, double expected)
	{
		// Arrange / Act / Assert
		CloseTo(HypothesisStatistics.TwoSidedP(t, df), expected);
	}

	[Theory]
	[InlineData(1, 1)]
	[InlineData(14, 2)]
	[InlineData(15, 2)]
	[InlineData(20, 2)]
	[InlineData(40, 3)]
	[InlineData(100, 4)]
	[InlineData(200, 4)]
	[InlineData(500, 5)]
	public void NeweyWestBandwidthShouldFollowTheAutomaticRule(int n, int expected)
	{
		// Arrange / Act / Assert
		HypothesisStatistics.NeweyWestBandwidth(n).ShouldBe(expected);
	}

	[Fact]
	public void OlsNeweyWestShouldMatchTheGoldenFitWithStudentTPValues()
	{
		// Act
		var fit = HypothesisStatistics.OlsNeweyWest(Y, X);

		// Assert
		CloseTo(fit.Intercept, 3.173546234509054);
		CloseTo(fit.Slope, 0.4472354623450907);
		CloseTo(fit.InterceptStandardError, 0.22042769147904265);
		CloseTo(fit.SlopeStandardError, 0.03610256899761668);
		CloseTo(fit.InterceptT, 14.397221207621191);
		CloseTo(fit.SlopeT, 12.387912405197953);
		CloseTo(fit.InterceptP, 2.555283395316717e-11); // t of 14.4 at df 18: far above the normal p 5.4e-47
		CloseTo(fit.SlopeP, 3.018720746145896e-10);
		CloseTo(fit.RSquared, 0.8591191293330982);
	}

	[Fact]
	public void OlsNeweyWestShouldReportZeroTWhenTheFitIsExact()
	{
		// Arrange
		var x = Enumerable.Range(0, 20).Select(i => (double)i).ToArray();
		var y = x.Select(v => 1.0 + (2.0 * v)).ToArray();

		// Act
		var fit = HypothesisStatistics.OlsNeweyWest(y, x);

		// Assert
		CloseTo(fit.Slope, 2.0);
		CloseTo(fit.SlopeT, 0.0);
		CloseTo(fit.SlopeP, 1.0);
		CloseTo(fit.RSquared, 1.0, 1e-12);
	}

	[Fact]
	public void PearsonRShouldMatchThePoc()
	{
		// Arrange / Act / Assert
		CloseTo(HypothesisStatistics.PearsonR(X, Y), 0.9268867942381628);
	}

	[Fact]
	public void Lag1AutocorrelationShouldMatchPandas()
	{
		// Arrange / Act / Assert
		CloseTo(HypothesisStatistics.Lag1Autocorrelation(X), -0.414147537344609);
		CloseTo(HypothesisStatistics.Lag1Autocorrelation(Y), -0.49808844413019693);
		HypothesisStatistics.Lag1Autocorrelation([3, 3, 3, 3, 3, 3]).ShouldBe(0.0);
		HypothesisStatistics.Lag1Autocorrelation([1, 2]).ShouldBe(0.0);
		CloseTo(HypothesisStatistics.Lag1Autocorrelation([1, 2, 4]), 0.9999999999999999);
	}

	[Fact]
	public void EffectiveNShouldMatchThePoc()
	{
		// Arrange / Act / Assert
		HypothesisStatistics.EffectiveN(X, Y).ShouldBe(13);
	}

	[Theory]
	[InlineData(26, 0.6, 1.0, 6)]
	[InlineData(18, 0.6, 1.0, 4)]
	[InlineData(3, 1.0 / 3.0, 1.0, 3)] // 1.5 rounds half to even to 2, then the floor of 3
	[InlineData(10, -1.0, 1.0, 10)] // a zero denominator returns n
	public void EffectiveNShouldRoundHalfToEven(int n, double r1x, double r1y, int expected)
	{
		// Arrange / Act / Assert
		HypothesisStatistics.EffectiveN(n, r1x, r1y).ShouldBe(expected);
	}

	[Theory]
	[InlineData(40, -0.4, 0.3)] // the POC's ratio 1.27 would report 51 on 40 pairs
	[InlineData(148, -0.2, 0.55)] // the live H6a shape (the POC reported 171 on 148), here a 185 cap
	[InlineData(10, -1.0, 0.5)] // ratio 3: 30 capped at 10
	public void EffectiveNShouldNeverExceedN(int n, double r1x, double r1y)
	{
		// Arrange / Act / Assert
		HypothesisStatistics.EffectiveN(n, r1x, r1y).ShouldBe(n);
	}

	[Fact]
	public void BenjaminiHochbergShouldEnforceMonotonicity()
	{
		// Act
		var adjusted = HypothesisStatistics.BenjaminiHochberg([0.01, 0.04, 0.03, 0.04, 0.5, 0.001]);

		// Assert
		adjusted.Length.ShouldBe(6);
		CloseTo(adjusted[0], 0.03);
		CloseTo(adjusted[1], 0.048);
		CloseTo(adjusted[2], 0.048);
		CloseTo(adjusted[3], 0.048);
		CloseTo(adjusted[4], 0.5);
		CloseTo(adjusted[5], 0.006);
		HypothesisStatistics.BenjaminiHochberg([]).ShouldBeEmpty();
	}

	private static void CloseTo(double actual, double expected, double relativeTolerance = 1e-9)
	{
		if (expected == 0.0)
		{
			actual.ShouldBe(0.0);
			return;
		}

		Math.Abs(actual - expected).ShouldBeLessThanOrEqualTo(relativeTolerance * Math.Abs(expected));
	}
}
