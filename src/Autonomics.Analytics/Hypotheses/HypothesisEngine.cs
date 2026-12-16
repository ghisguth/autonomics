using System;
using System.Collections.Generic;
using System.Linq;

using Autonomics.Models;

namespace Autonomics.Analytics.Hypotheses;

/// <summary>
/// The 14 POC hypothesis tests over dense Monday-Sunday weeks (F-403, docs/architecture/ANALYTICS.md §12):
/// first-differenced outcomes, Newey-West HAC standard errors, Quenouille effective n and Benjamini-Hochberg
/// verdicts. Pure calculator: weeks in, report out.
/// </summary>
public static class HypothesisEngine
{
	/// <summary>The least kept pairs a test is fitted on.</summary>
	public const int MinimumN = 15;

	/// <summary>The largest lag the H4 scan tries.</summary>
	public const int MaxScanLag = 10;

	/// <summary>Gets the 14 POC tests in POC order.</summary>
	public static IReadOnlyList<HypothesisDefinition> Definitions { get; } =
	[
		new("H1", HypothesisSeries.LeanRatioChange, HypothesisSeries.Vo2MaxChange, 0, 1),
		new("H2", HypothesisSeries.SleepScore, HypothesisSeries.Vo2MaxChange, 1, 1),
		new("H2b", HypothesisSeries.SleepScore, HypothesisSeries.HrvLastNight, 0, 1),
		new("H3", HypothesisSeries.HrvLastNight, HypothesisSeries.Vo2MaxChange, 1, 1),
		new("H4", HypothesisSeries.LoadAerobicHigh, HypothesisSeries.Vo2MaxChange, null, 1),
		new("H5", HypothesisSeries.LoadAnaerobic, HypothesisSeries.Vo2MaxChange, 1, 1),
		new("H6a", HypothesisSeries.Acwr, HypothesisSeries.RestingHrChange, 1, 1),
		new("H6b", HypothesisSeries.Acwr, HypothesisSeries.HrvChange, 1, -1),
		new("H7", HypothesisSeries.RestingHrChange, HypothesisSeries.Vo2MaxChange, 1, -1),
		new("H8", HypothesisSeries.TotalLoad, HypothesisSeries.Vo2MaxChange, 1, -1),
		new("H9a", HypothesisSeries.WeightLossWeek, HypothesisSeries.SleepScore, 1, -1),
		new("H9b", HypothesisSeries.WeightLossWeek, HypothesisSeries.HrvLastNight, 1, -1),
		new("H10", HypothesisSeries.StressAvg, HypothesisSeries.SleepScore, 0, -1),
		new("H10b", HypothesisSeries.Steps, HypothesisSeries.HrvLastNight, 0, -1),
	];

	/// <summary>Runs the 14 tests over dense consecutive weeks and applies Benjamini-Hochberg to the fitted ones.</summary>
	/// <param name="weeks">The dense Monday-Sunday weeks, oldest first.</param>
	/// <returns>The report with the tests, their fits and the H4 lag scan.</returns>
	/// <exception cref="ArgumentException">When the weeks are not consecutive Mondays.</exception>
	public static HypothesisReport Run(IReadOnlyList<HypothesisWeek> weeks)
	{
		ArgumentNullException.ThrowIfNull(weeks);
		for (var i = 1; i < weeks.Count; i++)
		{
			if (weeks[i].WeekStart != weeks[i - 1].WeekStart.AddDays(7))
			{
				throw new ArgumentException(
					$"Weeks must be consecutive Mondays: {weeks[i].WeekStart:yyyy-MM-dd} does not follow {weeks[i - 1].WeekStart:yyyy-MM-dd}.",
					nameof(weeks));
			}
		}

		var series = BuildSeries(weeks);
		var fits = new HypothesisFit[Definitions.Count];
		var scan = new List<HypothesisLagScanRow>();
		for (var d = 0; d < Definitions.Count; d++)
		{
			var definition = Definitions[d];
			if (definition.LagWeeks is null)
			{
				var (scanFit, scanRows) = ScanLags(definition, series, weeks);
				scan.AddRange(scanRows);
				fits[d] = scanFit;
			}
			else
			{
				fits[d] = Fit(definition, series, weeks, definition.LagWeeks.Value);
			}
		}

		var pRaw = new List<double>();
		foreach (var fit in fits)
		{
			if (fit.Failure == HypothesisFitFailure.None)
			{
				pRaw.Add(fit.PRaw!.Value);
			}
		}

		var pAdjusted = HypothesisStatistics.BenjaminiHochberg(pRaw);
		var results = new HypothesisResult[Definitions.Count];
		var next = 0;
		for (var d = 0; d < fits.Length; d++)
		{
			if (fits[d].Failure != HypothesisFitFailure.None)
			{
				results[d] = new HypothesisResult(Definitions[d], fits[d], null, HypothesisVerdict.InsufficientData, null);
				continue;
			}

			var fit = fits[d];
			var adjusted = pAdjusted[next];
			results[d] = new HypothesisResult(Definitions[d], fit, adjusted, VerdictOf(fit.PRaw!.Value, adjusted), Math.Sign(fit.Coefficient!.Value) == Definitions[d].ExpectedSign);
			next++;
		}

		return new HypothesisReport(weeks.Count, weeks.Count == 0 ? null : weeks[0].WeekStart, weeks.Count == 0 ? null : weeks[weeks.Count - 1].WeekStart, pRaw.Count, results, scan);
	}

	/// <summary>Maps a raw and a Benjamini-Hochberg p value to the POC verdict thresholds.</summary>
	/// <param name="pRaw">The raw p.</param>
	/// <param name="pAdjusted">The adjusted p.</param>
	/// <returns>Holds, Suggestive, Weak or NoEffect.</returns>
	public static HypothesisVerdict VerdictOf(double pRaw, double pAdjusted) =>
		pAdjusted < 0.05 ? HypothesisVerdict.Holds
		: pRaw < 0.05 ? HypothesisVerdict.Suggestive
		: pRaw < 0.10 ? HypothesisVerdict.Weak
		: HypothesisVerdict.NoEffect;

	// One column per HypothesisSeries member, indexed by its number.
	private static double?[][] BuildSeries(IReadOnlyList<HypothesisWeek> weeks)
	{
		var count = weeks.Count;
		var vo2 = weeks.Select(w => w.Vo2Max).ToArray();
		var restingHr = weeks.Select(w => w.RestingHrBpm).ToArray();
		var hrv = weeks.Select(w => w.HrvLastNightMs).ToArray();
		var sleep = weeks.Select(w => w.SleepScore).ToArray();
		var stress = weeks.Select(w => w.StressAvg).ToArray();
		var loadLow = weeks.Select(w => w.LoadAerobicLow).ToArray();
		var loadHigh = weeks.Select(w => w.LoadAerobicHigh).ToArray();
		var loadAnaerobic = weeks.Select(w => w.LoadAnaerobic).ToArray();
		var acwr = weeks.Select(w => w.Acwr).ToArray();
		var steps = weeks.Select(w => w.Steps).ToArray();
		var weight = weeks.Select(w => w.WeightKg).ToArray();
		var leanRatio = new double?[count];
		var totalLoad = new double?[count];
		var weightLossWeek = new double?[count];
		for (var i = 0; i < count; i++)
		{
			var bodyFat = weeks[i].BodyFatPercent;
			leanRatio[i] = bodyFat is not null && bodyFat.Value > 1.0 ? 1.0 - (bodyFat.Value / 100.0) : null;
			var total = 0.0;
			var hasLoad = false;
			AddLoad(ref total, ref hasLoad, loadLow[i]);
			AddLoad(ref total, ref hasLoad, loadHigh[i]);
			AddLoad(ref total, ref hasLoad, loadAnaerobic[i]);
			totalLoad[i] = hasLoad ? total : null;
			var currentWeight = weight[i];
			var previousWeight = i >= 1 ? weight[i - 1] : null;
			double? weightDiff = currentWeight is not null && previousWeight is not null ? currentWeight.Value - previousWeight.Value : null;
			weightLossWeek[i] = weightDiff is null ? null : weightDiff.Value < 0 ? 1.0 : 0.0;
		}

		var series = new double?[Enum.GetValues<HypothesisSeries>().Length][];
		series[(int)HypothesisSeries.Vo2MaxChange] = Diff(vo2);
		series[(int)HypothesisSeries.LeanRatioChange] = Diff(leanRatio);
		series[(int)HypothesisSeries.SleepScore] = sleep;
		series[(int)HypothesisSeries.HrvLastNight] = hrv;
		series[(int)HypothesisSeries.LoadAerobicHigh] = loadHigh;
		series[(int)HypothesisSeries.LoadAnaerobic] = loadAnaerobic;
		series[(int)HypothesisSeries.Acwr] = acwr;
		series[(int)HypothesisSeries.RestingHrChange] = Diff(restingHr);
		series[(int)HypothesisSeries.HrvChange] = Diff(hrv);
		series[(int)HypothesisSeries.TotalLoad] = totalLoad;
		series[(int)HypothesisSeries.WeightLossWeek] = weightLossWeek;
		series[(int)HypothesisSeries.StressAvg] = stress;
		series[(int)HypothesisSeries.Steps] = steps;
		return series;
	}

	private static void AddLoad(ref double total, ref bool hasLoad, double? load)
	{
		if (load is not null)
		{
			total += load.Value;
			hasLoad = true;
		}
	}

	private static double?[] Diff(double?[] values)
	{
		var diff = new double?[values.Length];
		for (var i = 1; i < values.Length; i++)
		{
			var current = values[i];
			var previous = values[i - 1];
			if (current is not null && previous is not null)
			{
				diff[i] = current.Value - previous.Value;
			}
		}

		return diff;
	}

	// The H4 scan: every lag from 1 to MaxScanLag is fitted, and the fitted lag with the smallest raw p is best
	// (the first on a tie); without a fitted lag the lag-1 fit stands in and no row is best.
	private static (HypothesisFit Fit, List<HypothesisLagScanRow> Rows) ScanLags(HypothesisDefinition definition, double?[][] series, IReadOnlyList<HypothesisWeek> weeks)
	{
		var lagFits = new HypothesisFit[MaxScanLag];
		for (var k = 0; k < MaxScanLag; k++)
		{
			lagFits[k] = Fit(definition, series, weeks, k + 1);
		}

		var best = -1;
		var bestP = double.PositiveInfinity;
		for (var k = 0; k < MaxScanLag; k++)
		{
			if (lagFits[k].Failure != HypothesisFitFailure.None)
			{
				continue;
			}

			var p = lagFits[k].PRaw!.Value;
			if (best < 0 || p < bestP)
			{
				best = k;
				bestP = p;
			}
		}

		var rows = new List<HypothesisLagScanRow>(MaxScanLag);
		for (var k = 0; k < MaxScanLag; k++)
		{
			rows.Add(new HypothesisLagScanRow(lagFits[k], k == best));
		}

		return (best >= 0 ? lagFits[best] : lagFits[0], rows);
	}

	// The POC's run_simple: shift the predictor by the lag, keep the rows with both values, and fit when at
	// least MinimumN pairs remain and the predictor is not constant.
	private static HypothesisFit Fit(HypothesisDefinition definition, double?[][] series, IReadOnlyList<HypothesisWeek> weeks, int lag)
	{
		var predictor = series[(int)definition.Predictor];
		var outcome = series[(int)definition.Outcome];
		var xs = new List<double>(weeks.Count);
		var ys = new List<double>(weeks.Count);
		var first = -1;
		var last = -1;
		for (var i = 0; i < weeks.Count; i++)
		{
			var x = i - lag >= 0 ? predictor[i - lag] : null;
			var y = outcome[i];
			if (x is null || y is null)
			{
				continue;
			}

			if (first < 0)
			{
				first = i;
			}

			last = i;
			xs.Add(x.Value);
			ys.Add(y.Value);
		}

		var n = xs.Count;
		if (n < MinimumN)
		{
			return NotFitted(lag, n, HypothesisFitFailure.InsufficientData);
		}

		var xArray = xs.ToArray();
		var yArray = ys.ToArray();
		var meanX = xArray.Average();
		var spread = 0.0;
		foreach (var value in xArray)
		{
			spread += (value - meanX) * (value - meanX);
		}

		if (spread <= 1e-12)
		{
			return NotFitted(lag, n, HypothesisFitFailure.ConstantPredictor);
		}

		var fit = HypothesisStatistics.OlsNeweyWest(yArray, xArray);
		return new HypothesisFit(lag, n, HypothesisStatistics.EffectiveN(xArray, yArray), weeks[first].WeekStart, weeks[last].WeekStart, HypothesisStatistics.PearsonR(xArray, yArray), fit.Slope, fit.SlopeStandardError, fit.SlopeT, fit.SlopeP, fit.RSquared, HypothesisFitFailure.None);
	}

	private static HypothesisFit NotFitted(int lag, int n, HypothesisFitFailure failure) =>
		new(lag, n, n, null, null, null, null, null, null, null, null, failure);
}
