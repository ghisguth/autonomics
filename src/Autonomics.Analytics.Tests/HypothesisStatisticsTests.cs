using Autonomics.Analytics.Hypotheses;

using Shouldly;

using Xunit;

namespace Autonomics.Analytics.Tests;

/// <summary>
/// Parity of the statistics primitives with one POC run (analyze_hypotheses.py in the POC venv, pandas 3.1.2,
/// numpy 2.5.5, verified 2026-12-14): every expected value is that run's output; relative tolerance 1e-12 for
/// <c>Erfc</c>, 1e-9 elsewhere, and an expected 0.0 is asserted exactly.
/// </summary>
public sealed class HypothesisStatisticsTests
{
	private static readonly double[] X = [.. Enumerable.Range(0, 20).Select(i => (double)(i * 7 % 11))];

	private static readonly double[] Y = [.. Enumerable.Range(0, 20).Select(i => 2.0 + (0.5 * (i * 7 % 11)) + (i * 5 % 7 * 0.3))];

	[Theory]
	[InlineData(0.0, 1.0)]
	[InlineData(0.5, 0.4795001221869535)]
	[InlineData(1.0, 0.15729920705028516)]
	[InlineData(1.4999, 0.033906748337704726)]
	[InlineData(1.5, 0.033894853524689274)]
	[InlineData(2.0, 0.0046777349810472645)]
	[InlineData(5.0, 1.537459794428035e-12)]
	[InlineData(10.97, 2.792823912659001e-54)]
	[InlineData(-1.0, 1.8427007929497148)]
	[InlineData(-2.0, 1.9953222650189528)]
	[InlineData(30.0, 0.0)]
	public void ErfcShouldMatchPython(double x, double expected)
	{
		// Arrange / Act / Assert
		CloseTo(HypothesisStatistics.Erfc(x), expected, 1e-12);
	}

	[Theory]
	[InlineData(0.0, 1.0)]
	[InlineData(1.0, 0.3173105078629141)]
	[InlineData(1.959963984540054, 0.05000000000000004)]
	[InlineData(-2.5, 0.012419330651552275)]
	[InlineData(15.516715464749952, 2.673919308656452e-54)]
	[InlineData(40.0, 0.0)]
	public void TwoSidedPShouldMatchPython(double t, double expected)
	{
		// Arrange / Act / Assert
		CloseTo(HypothesisStatistics.TwoSidedP(t), expected);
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
	public void OlsNeweyWestShouldMatchThePoc()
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
		CloseTo(fit.InterceptP, 5.386608717176156e-47);
		CloseTo(fit.SlopeP, 3.0385042935570703e-35);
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
