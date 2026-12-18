using Autonomics.Analytics.Hypotheses;
using Autonomics.Models;

using Shouldly;

using Xunit;

namespace Autonomics.Analytics.Tests;

/// <summary>
/// The engine against the POC: the golden weeks below are the brief's invented series run through the POC itself
/// (analyze_hypotheses.py in the POC venv, pandas 3.1.2 / numpy 2.5.5, verified 2026-12-14), so every fit value
/// is the POC's output. M4.60 departs on purpose: the p values are the two-sided Student's t (df n − 2) of the
/// POC's own t statistics and the effective n is capped at n; those columns come from an independent Python
/// implementation of the same formulas, validated against the closed forms and the POC's normal p values.
/// </summary>
public sealed class HypothesisEngineTests
{
	// The POC's window_end for H1 is 2026-09-21 (its last week with both d_lean_ratio and d_vo2), not 2026-10-05.
	private static readonly (string key, int lag, int n, int effectiveN, DateOnly? windowStart, DateOnly? windowEnd, double? pearsonR,
		double? coefficient, double? standardError, double? tStatistic, double? pRaw, double? pAdjusted, double? rSquared,
		HypothesisFitFailure failure, HypothesisVerdict verdict, bool? sign)[] GoldenRows =
	[
		("H1", 0, 15, 15, new DateOnly(2026, 1, 12), new DateOnly(2026, 9, 21), 0.12216944435630976, 6.66666666666679, 15.985590219012762,
			0.41704225964316693, 0.6834520606702742, 0.6834520606702742, 0.014925373134329956, HypothesisFitFailure.None, HypothesisVerdict.NoEffect, true),
		("H2", 1, 31, 17, new DateOnly(2026, 1, 12), new DateOnly(2026, 10, 5), 0.09452578185263975, 0.0056555269922876905, 0.010315697644559033,
			0.548244741863937, 0.5877198038357703, 0.6834520606702742, 0.008935123434852699, HypothesisFitFailure.None, HypothesisVerdict.NoEffect, true),
		("H2b", 0, 40, 32, new DateOnly(2026, 1, 5), new DateOnly(2026, 10, 5), 0.6887619537877616, 0.5885455355816305, 0.09703981654169129,
			6.0649901922348874, 4.6363498220853617e-07, 2.781809893251217e-06, 0.4743930289855345, HypothesisFitFailure.None, HypothesisVerdict.Holds, true),
		("H3", 1, 31, 22, new DateOnly(2026, 1, 12), new DateOnly(2026, 10, 5), 0.11638477847977094, 0.009134136901470524, 0.015028612123200854,
			0.6077831290468556, 0.5480618155197099, 0.6834520606702742, 0.013545416661785437, HypothesisFitFailure.None, HypothesisVerdict.NoEffect, true),
		("H4", 7, 27, 18, new DateOnly(2026, 2, 23), new DateOnly(2026, 10, 5), -0.223996149168192, -0.0012399182308121016, 0.0012550550814858829,
			-0.9879392937432989, 0.3326482923269285, 0.6834520606702742, 0.05017427484217862, HypothesisFitFailure.None, HypothesisVerdict.NoEffect, false),
		("H5", 1, 28, 18, new DateOnly(2026, 2, 16), new DateOnly(2026, 10, 5), 0.09469147429218978, 0.0038936372269706143, 0.00825038330742398,
			0.4719341007425661, 0.6409106137315652, 0.6834520606702742, 0.008966475303628596, HypothesisFitFailure.None, HypothesisVerdict.NoEffect, true),
		("H6a", 1, 13, 13, null, null, null, null, null, null, null, null, null,
			HypothesisFitFailure.InsufficientData, HypothesisVerdict.InsufficientData, null),
		("H6b", 1, 13, 13, null, null, null, null, null, null, null, null, null,
			HypothesisFitFailure.InsufficientData, HypothesisVerdict.InsufficientData, null),
		("H7", 1, 30, 23, new DateOnly(2026, 1, 19), new DateOnly(2026, 10, 5), 0.25418473894254406, 0.038548752834466446, 0.030221849864617786,
			1.2755259193977195, 0.21260446325842808, 0.6378133897752842, 0.06460988151128921, HypothesisFitFailure.None, HypothesisVerdict.NoEffect, false),
		("H8", 1, 31, 17, new DateOnly(2026, 1, 12), new DateOnly(2026, 10, 5), 0.10759800309673495, 0.0005051167477864334, 0.0009593283361171312,
			0.5265316667606075, 0.6025232089791938, 0.6834520606702742, 0.011577330270405084, HypothesisFitFailure.None, HypothesisVerdict.NoEffect, false),
		("H9a", 1, 26, 19, new DateOnly(2026, 1, 19), new DateOnly(2026, 10, 5), -0.10793189941392436, -1.0, 1.384139529517122,
			-0.7224705159232503, 0.4769868194156871, 0.6834520606702742, 0.011649294911097563, HypothesisFitFailure.None, HypothesisVerdict.NoEffect, true),
		("H9b", 1, 26, 20, new DateOnly(2026, 1, 19), new DateOnly(2026, 10, 5), -0.12423494608960617, -0.9812030075188147, 1.4154445876481747,
			-0.6932118827407634, 0.49483108329999437, 0.6834520606702742, 0.015434321829887354, HypothesisFitFailure.None, HypothesisVerdict.NoEffect, true),
		("H10", 0, 40, 24, new DateOnly(2026, 1, 5), new DateOnly(2026, 10, 5), -0.9387432935236145, -1.0103252452245783, 0.06511205593218368,
			-15.516715464749952, 4.961063324734369e-18, 5.953275989681243e-17, 0.881238971135563, HypothesisFitFailure.None, HypothesisVerdict.Holds, true),
		("H10b", 0, 40, 40, new DateOnly(2026, 1, 5), new DateOnly(2026, 10, 5), 0.15992558852757902, 4.790419161677245e-05, 3.0550238168511874e-05,
			1.5680464208670981, 0.1251609229047036, 0.5006436916188144, 0.02557619386589205, HypothesisFitFailure.None, HypothesisVerdict.NoEffect, false),
	];

	private static readonly (int lag, int n, int effectiveN, DateOnly windowStart, double pearsonR, double coefficient,
		double standardError, double tStatistic, double pRaw, bool isBest)[] ScanRows =
	[
		(1, 31, 18, new DateOnly(2026, 1, 12), 0.13301159640924232, 0.0007482529401738472, 0.0012604696158888269, 0.5936302872689341, 0.5573617355654961, false),
		(2, 30, 16, new DateOnly(2026, 1, 19), -0.1707834920896445, -0.0010406317000470587, 0.0014757637354554135, -0.7051479007416623, 0.4865432490998445, false),
		(3, 29, 16, new DateOnly(2026, 1, 26), 0.14201001825697393, 0.0008527498091672261, 0.001327071778278479, 0.6425800195023672, 0.5259160928484388, false),
		(4, 28, 15, new DateOnly(2026, 2, 16), 0.06440672384491226, 0.00037952218430033127, 0.001272203124632509, 0.29831885879855924, 0.7678309334363286, false),
		(5, 28, 16, new DateOnly(2026, 2, 16), -0.06673442030698251, -0.00039684588952669, 0.0011004027786468145, -0.3606369387895391, 0.7212844266225682, false),
		(6, 28, 18, new DateOnly(2026, 2, 16), 0.16525172148824513, 0.0008960449178432731, 0.001215850452622804, 0.736969679050862, 0.4677394550189462, false),
		(7, 27, 18, new DateOnly(2026, 2, 23), -0.223996149168192, -0.0012399182308121016, 0.0012550550814858829, -0.9879392937432989, 0.3326482923269285, true),
		(8, 26, 17, new DateOnly(2026, 3, 2), 0.06627131771848675, 0.00035352430935199847, 0.0011046143447956793, 0.3200431997082112, 0.751705208070161, false),
		(9, 25, 16, new DateOnly(2026, 3, 9), -0.0966242935169539, -0.0005492093356627608, 0.0011343013131257166, -0.4841829320900124, 0.6328346095695762, false),
		(10, 24, 14, new DateOnly(2026, 3, 16), 0.10477677342832645, 0.0005811772681053114, 0.0011867719152940572, 0.48971269088492697, 0.6291848709751181, false),
	];

	[Fact]
	public void DefinitionsShouldListTheFourteenPocTestsInOrder()
	{
		// Arrange
		var expected = new (string key, HypothesisSeries predictor, HypothesisSeries outcome, int? lagWeeks, int expectedSign)[]
		{
			("H1", HypothesisSeries.LeanRatioChange, HypothesisSeries.Vo2MaxChange, 0, 1),
			("H2", HypothesisSeries.SleepScore, HypothesisSeries.Vo2MaxChange, 1, 1),
			("H2b", HypothesisSeries.SleepScore, HypothesisSeries.HrvLastNight, 0, 1),
			("H3", HypothesisSeries.HrvLastNight, HypothesisSeries.Vo2MaxChange, 1, 1),
			("H4", HypothesisSeries.LoadAerobicHigh, HypothesisSeries.Vo2MaxChange, null, 1),
			("H5", HypothesisSeries.LoadAnaerobic, HypothesisSeries.Vo2MaxChange, 1, 1),
			("H6a", HypothesisSeries.Acwr, HypothesisSeries.RestingHrChange, 1, 1),
			("H6b", HypothesisSeries.Acwr, HypothesisSeries.HrvChange, 1, -1),
			("H7", HypothesisSeries.RestingHrChange, HypothesisSeries.Vo2MaxChange, 1, -1),
			("H8", HypothesisSeries.TotalLoad, HypothesisSeries.Vo2MaxChange, 1, -1),
			("H9a", HypothesisSeries.WeightLossWeek, HypothesisSeries.SleepScore, 1, -1),
			("H9b", HypothesisSeries.WeightLossWeek, HypothesisSeries.HrvLastNight, 1, -1),
			("H10", HypothesisSeries.StressAvg, HypothesisSeries.SleepScore, 0, -1),
			("H10b", HypothesisSeries.Steps, HypothesisSeries.HrvLastNight, 0, -1),
		};

		// Act
		var definitions = HypothesisEngine.Definitions;

		// Assert
		definitions.Count.ShouldBe(expected.Length);
		for (var i = 0; i < expected.Length; i++)
		{
			definitions[i].Key.ShouldBe(expected[i].key);
			definitions[i].Predictor.ShouldBe(expected[i].predictor);
			definitions[i].Outcome.ShouldBe(expected[i].outcome);
			definitions[i].LagWeeks.ShouldBe(expected[i].lagWeeks);
			definitions[i].ExpectedSign.ShouldBe(expected[i].expectedSign);
		}
	}

	[Fact]
	public void RunShouldMatchThePocOnTheGoldenWeeks()
	{
		// Act
		var report = HypothesisEngine.Run(GoldenWeeks());

		// Assert
		report.Weeks.ShouldBe(40);
		report.FirstWeek.ShouldBe(new DateOnly(2026, 1, 5));
		report.LastWeek.ShouldBe(new DateOnly(2026, 10, 5));
		report.FamilySize.ShouldBe(12);
		report.Tests.Count.ShouldBe(14);
		foreach (var (key, lag, n, effectiveN, windowStart, windowEnd, pearsonR, coefficient, standardError, tStatistic, pRaw, pAdjusted, rSquared, failure, verdict, sign) in GoldenRows)
		{
			var result = report.Tests.Single(t => t.Definition.Key == key);
			result.Fit.LagWeeks.ShouldBe(lag);
			result.Fit.N.ShouldBe(n);
			result.Fit.EffectiveN.ShouldBe(effectiveN);
			result.Fit.WindowStart.ShouldBe(windowStart);
			result.Fit.WindowEnd.ShouldBe(windowEnd);
			result.Fit.Failure.ShouldBe(failure);
			CloseToNullable(result.Fit.PearsonR, pearsonR);
			CloseToNullable(result.Fit.Coefficient, coefficient);
			CloseToNullable(result.Fit.StandardError, standardError);
			CloseToNullable(result.Fit.TStatistic, tStatistic);
			CloseToNullable(result.Fit.PRaw, pRaw);
			CloseToNullable(result.PAdjusted, pAdjusted);
			CloseToNullable(result.Fit.RSquared, rSquared);
			result.Verdict.ShouldBe(verdict);
			result.SignAsExpected.ShouldBe(sign);
		}
	}

	[Fact]
	public void RunShouldScanAerobicHighLagsAndPickTheSmallestP()
	{
		// Act
		var report = HypothesisEngine.Run(GoldenWeeks());

		// Assert
		report.AerobicHighLagScan.Count.ShouldBe(ScanRows.Length);
		foreach (var (lag, n, effectiveN, windowStart, pearsonR, coefficient, standardError, tStatistic, pRaw, isBest) in ScanRows)
		{
			var row = report.AerobicHighLagScan[lag - 1];
			row.Fit.LagWeeks.ShouldBe(lag);
			row.Fit.N.ShouldBe(n);
			row.Fit.EffectiveN.ShouldBe(effectiveN);
			row.Fit.WindowStart.ShouldBe(windowStart);
			row.Fit.WindowEnd.ShouldBe(new DateOnly(2026, 10, 5));
			row.Fit.Failure.ShouldBe(HypothesisFitFailure.None);
			CloseTo(row.Fit.PearsonR!.Value, pearsonR);
			CloseTo(row.Fit.Coefficient!.Value, coefficient);
			CloseTo(row.Fit.StandardError!.Value, standardError);
			CloseTo(row.Fit.TStatistic!.Value, tStatistic);
			CloseTo(row.Fit.PRaw!.Value, pRaw);
			row.IsBest.ShouldBe(isBest);
		}

		report.AerobicHighLagScan.Count(r => r.IsBest).ShouldBe(1);
		var best = report.AerobicHighLagScan.Single(r => r.IsBest);
		best.Fit.LagWeeks.ShouldBe(7);
		var h4 = report.Tests.Single(t => t.Definition.Key == "H4");
		h4.Fit.LagWeeks.ShouldBe(7);
		h4.Fit.ShouldBe(best.Fit);
	}

	[Fact]
	public void RunShouldReportAConstantPredictorInsteadOfFittingIt()
	{
		// Arrange: weight rises every week, so the weight-loss flag is a constant 0 (the POC would fit it with pinv).
		var weeks = new HypothesisWeek[20];
		for (var i = 0; i < weeks.Length; i++)
		{
			weeks[i] = new HypothesisWeek
			{
				WeekStart = new DateOnly(2026, 1, 5).AddDays(7 * i),
				WeightKg = 80.0 + (0.5 * i),
				SleepScore = 70.0 + (i * 3 % 5),
				HrvLastNightMs = 50.0 + (i * 7 % 6),
			};
		}

		// Act
		var report = HypothesisEngine.Run(weeks);

		// Assert
		foreach (var key in new[] { "H9a", "H9b" })
		{
			var result = report.Tests.Single(t => t.Definition.Key == key);
			result.Fit.Failure.ShouldBe(HypothesisFitFailure.ConstantPredictor);
			result.Fit.N.ShouldBe(18);
			result.Fit.EffectiveN.ShouldBe(18);
			result.Fit.WindowStart.ShouldBeNull();
			result.Fit.PRaw.ShouldBeNull();
			result.PAdjusted.ShouldBeNull();
			result.Verdict.ShouldBe(HypothesisVerdict.InsufficientData);
			result.SignAsExpected.ShouldBeNull();
		}

		var h2b = report.Tests.Single(t => t.Definition.Key == "H2b");
		h2b.Fit.Failure.ShouldBe(HypothesisFitFailure.None);
		h2b.Fit.N.ShouldBe(20);
		CloseTo(h2b.Fit.PRaw!.Value, 0.3035315444882827);
		report.FamilySize.ShouldBe(1);
	}

	[Fact]
	public void RunShouldNotFitFourteenPairs()
	{
		// Arrange: the same series at 14 and 15 weeks; H2b (lag 0) keeps one pair per week, the rest have none.
		static HypothesisWeek[] Weeks(int count)
		{
			var weeks = new HypothesisWeek[count];
			for (var i = 0; i < count; i++)
			{
				weeks[i] = new HypothesisWeek
				{
					WeekStart = new DateOnly(2026, 1, 5).AddDays(7 * i),
					SleepScore = 70.0 + (i * 3 % 5),
					HrvLastNightMs = 50.0 + (i * 7 % 6),
				};
			}

			return weeks;
		}

		// Act
		var fourteen = HypothesisEngine.Run(Weeks(14));
		var fifteen = HypothesisEngine.Run(Weeks(15));

		// Assert
		var h2b14 = fourteen.Tests.Single(t => t.Definition.Key == "H2b");
		h2b14.Fit.Failure.ShouldBe(HypothesisFitFailure.InsufficientData);
		h2b14.Fit.N.ShouldBe(14);
		h2b14.Fit.EffectiveN.ShouldBe(14);
		h2b14.Verdict.ShouldBe(HypothesisVerdict.InsufficientData);
		h2b14.PAdjusted.ShouldBeNull();
		foreach (var result in fourteen.Tests.Where(t => t.Definition.Key != "H2b"))
		{
			result.Fit.Failure.ShouldBe(HypothesisFitFailure.InsufficientData);
			result.Fit.N.ShouldBe(0);
		}

		var h2b15 = fifteen.Tests.Single(t => t.Definition.Key == "H2b");
		h2b15.Fit.Failure.ShouldBe(HypothesisFitFailure.None);
		h2b15.Fit.N.ShouldBe(15);
	}

	[Fact]
	public void RunShouldNotCountAFlatWeekAsWeightLoss()
	{
		// Arrange: weight falls every second week (delta alternates 0, -0.5), so the weight-loss flag
		// alternates 0, 1; counting a flat week as a loss makes the predictor constant. POC run on this
		// frame (2026-12-14): H9a n 18, n_eff 6, window 2026-01-19..2026-05-18, coef -0.3333333333333428.
		var weeks = new HypothesisWeek[20];
		for (var i = 0; i < weeks.Length; i++)
		{
			weeks[i] = new HypothesisWeek
			{
				WeekStart = new DateOnly(2026, 1, 5).AddDays(7 * i),
				WeightKg = 80.0 - (0.5 * (i / 2)),
				SleepScore = 70.0 + (i * 3 % 5),
			};
		}

		// Act
		var report = HypothesisEngine.Run(weeks);

		// Assert
		var h9a = report.Tests.Single(t => t.Definition.Key == "H9a");
		h9a.Fit.Failure.ShouldBe(HypothesisFitFailure.None);
		h9a.Fit.N.ShouldBe(18);
		h9a.Fit.EffectiveN.ShouldBe(6);
		h9a.Fit.WindowStart.ShouldBe(new DateOnly(2026, 1, 19));
		CloseTo(h9a.Fit.Coefficient!.Value, -0.3333333333333428);
		CloseTo(h9a.Fit.PRaw!.Value, 0.6936109532506975);
	}

	[Fact]
	public void RunShouldAnswerInsufficientWithoutWeeks()
	{
		// Act
		var report = HypothesisEngine.Run([]);

		// Assert
		report.Tests.Count.ShouldBe(14);
		foreach (var result in report.Tests)
		{
			result.Fit.Failure.ShouldBe(HypothesisFitFailure.InsufficientData);
			result.Fit.N.ShouldBe(0);
			result.Fit.EffectiveN.ShouldBe(0);
			result.PAdjusted.ShouldBeNull();
			result.Verdict.ShouldBe(HypothesisVerdict.InsufficientData);
			result.SignAsExpected.ShouldBeNull();
		}

		report.AerobicHighLagScan.Count.ShouldBe(HypothesisEngine.MaxScanLag);
		report.AerobicHighLagScan.ShouldAllBe(r => !r.IsBest);
		report.Tests.Single(t => t.Definition.Key == "H4").Fit.LagWeeks.ShouldBe(1);
		report.FamilySize.ShouldBe(0);
		report.Weeks.ShouldBe(0);
		report.FirstWeek.ShouldBeNull();
		report.LastWeek.ShouldBeNull();
	}

	[Fact]
	public void RunShouldRejectWeeksThatAreNotConsecutive()
	{
		// Arrange
		var weeks = new[]
		{
			new HypothesisWeek { WeekStart = new DateOnly(2026, 1, 5) },
			new HypothesisWeek { WeekStart = new DateOnly(2026, 1, 19) },
		};

		// Act / Assert
		Should.Throw<ArgumentException>(() => HypothesisEngine.Run(weeks));
	}

	[Theory]
	[InlineData(0.01, 0.049, HypothesisVerdict.Holds)]
	[InlineData(0.01, 0.05, HypothesisVerdict.Suggestive)]
	[InlineData(0.0499, 0.2, HypothesisVerdict.Suggestive)]
	[InlineData(0.05, 0.2, HypothesisVerdict.Weak)]
	[InlineData(0.0999, 0.3, HypothesisVerdict.Weak)]
	[InlineData(0.10, 0.3, HypothesisVerdict.NoEffect)]
	public void VerdictOfShouldFollowThePocThresholds(double pRaw, double pAdjusted, HypothesisVerdict expected)
	{
		// Arrange / Act / Assert
		HypothesisEngine.VerdictOf(pRaw, pAdjusted).ShouldBe(expected);
	}

	// The brief's golden series, integer % and / on i, the rest double, left to right as written.
	private static HypothesisWeek[] GoldenWeeks()
	{
		var weeks = new HypothesisWeek[40];
		for (var i = 0; i < weeks.Length; i++)
		{
			var stress = 25.0 + (i * 7 % 13);
			var sleep = 100.0 - stress + (i * 3 % 5);
			weeks[i] = new HypothesisWeek
			{
				WeekStart = new DateOnly(2026, 1, 5).AddDays(7 * i),
				Vo2Max = i % 9 == 4 ? null : 45.0 + (0.1 * (i / 2)) + (0.1 * (i * 7 % 5)),
				RestingHrBpm = 50.0 + (i * 5 % 7 * 0.5),
				HrvLastNightMs = 20.0 + (0.5 * sleep) + (i * 11 % 9) - 4.0,
				SleepScore = sleep,
				StressAvg = stress,
				LoadAerobicLow = 200.0 + (i * 17 % 23 * 4.0),
				LoadAerobicHigh = 100.0 + (i * 13 % 29 * 5.0),
				LoadAnaerobic = i < 3 ? null : 10.0 + (i * 3 % 8 * 2.5),
				Acwr = i < 26 ? null : 0.8 + (i * 7 % 6 * 0.1),
				Steps = 60000.0 + (i * 37 % 41 * 1000.0),
				WeightKg = i % 6 == 5 ? null : 82.0 - (0.1 * i) + (i * 3 % 4 * 0.2),
				BodyFatPercent = i % 4 == 2 ? null : 20.0 - (0.05 * i) + (i * 5 % 3 * 0.3),
			};
		}

		return weeks;
	}

	private static void CloseTo(double actual, double expected)
	{
		if (expected == 0.0)
		{
			actual.ShouldBe(0.0);
			return;
		}

		Math.Abs(actual - expected).ShouldBeLessThanOrEqualTo(1e-9 * Math.Abs(expected));
	}

	private static void CloseToNullable(double? actual, double? expected)
	{
		if (expected is null)
		{
			actual.ShouldBeNull();
			return;
		}

		actual.ShouldNotBeNull();
		CloseTo(actual.Value, expected.Value);
	}
}
