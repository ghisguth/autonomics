using System;
using System.Collections.Generic;
using System.Linq;

namespace Autonomics.Analytics.Hypotheses;

/// <summary>
/// The statistical primitives of the hypothesis engine, ported from the POC's <c>analyze_hypotheses.py</c>
/// (F-403, docs/architecture/ANALYTICS.md §12). Every operation order is the POC's: it is the order of CPython's
/// fallback <c>erfc</c> and of the POC's numpy code, and the goldens hold to 1e-9 relative.
/// </summary>
public static class HypothesisStatistics
{
	/// <summary>The square root of pi, the normalisation of the <c>erfc</c> series and continued fraction.</summary>
	private const double SqrtPi = 1.772453850905516027298167483341145182798;

	/// <summary>Computes the complementary error function erfc(x) with CPython's fallback algorithm: a series
	/// below 1.5, a continued fraction above; it agrees with Python's <c>math.erfc</c> to 5.8e-14 relative on
	/// [-6, 26).</summary>
	/// <param name="x">The argument.</param>
	/// <returns>erfc(x), or <paramref name="x"/> itself when it is NaN.</returns>
	public static double Erfc(double x)
	{
		if (double.IsNaN(x))
		{
			return x;
		}

		var ax = Math.Abs(x);
		if (ax < 1.5)
		{
			return 1.0 - ErfSeries(x);
		}

		var cf = ErfcContinuedFraction(ax);
		return x > 0.0 ? cf : 2.0 - cf;
	}

	/// <summary>Computes P(Z &gt; z) for the standard normal.</summary>
	/// <param name="z">The z value.</param>
	/// <returns>0.5 * erfc(z / sqrt(2)).</returns>
	public static double NormSf(double z) => 0.5 * Erfc(z / Math.Sqrt(2.0));

	/// <summary>Computes the two-sided normal p of a t statistic (the POC's normal approximation).</summary>
	/// <param name="t">The t statistic.</param>
	/// <returns>min(1, 2 * NormSf(|t|)).</returns>
	public static double TwoSidedP(double t) => Math.Min(1.0, 2.0 * NormSf(Math.Abs(t)));

	/// <summary>Computes the Newey-West bandwidth, floor(4 * (n / 100)^(2/9)), at least 1.</summary>
	/// <param name="n">The number of observations.</param>
	/// <returns>The bandwidth.</returns>
	public static int NeweyWestBandwidth(int n) => Math.Max(1, (int)Math.Floor(4.0 * Math.Pow(n / 100.0, 2.0 / 9.0)));

	/// <summary>Fits y = b0 + b1 * x by OLS with Bartlett Newey-West HAC standard errors, the POC's
	/// <c>ols_newey_west</c> unrolled to its two columns; the caller guarantees a non-constant x.</summary>
	/// <param name="y">The outcome values.</param>
	/// <param name="x">The predictor values.</param>
	/// <returns>The fit with HAC standard errors, t statistics, p values and R squared.</returns>
	public static RegressionFit OlsNeweyWest(IReadOnlyList<double> y, IReadOnlyList<double> x)
	{
		ArgumentNullException.ThrowIfNull(y);
		ArgumentNullException.ThrowIfNull(x);
		var n = y.Count;
		var bw = NeweyWestBandwidth(n);
		var sx = 0.0;
		var sxx = 0.0;
		var sy = 0.0;
		var sxy = 0.0;
		for (var i = 0; i < n; i++)
		{
			sx += x[i];
			sxx += x[i] * x[i];
			sy += y[i];
			sxy += x[i] * y[i];
		}

		var det = (n * sxx) - (sx * sx);
		var i00 = sxx / det;
		var i01 = -sx / det;
		var i11 = n / det;
		var b0 = (i00 * sy) + (i01 * sxy);
		var b1 = (i01 * sy) + (i11 * sxy);
		var s0 = new double[n];
		var s1 = new double[n];
		for (var i = 0; i < n; i++)
		{
			var e = y[i] - (b0 + (b1 * x[i]));
			s0[i] = e;
			s1[i] = x[i] * e;
		}

		var s00 = 0.0;
		var s01 = 0.0;
		var s10 = 0.0;
		var s11 = 0.0;
		for (var i = 0; i < n; i++)
		{
			s00 += s0[i] * s0[i];
			s01 += s0[i] * s1[i];
			s10 += s0[i] * s1[i];
			s11 += s1[i] * s1[i];
		}

		s00 /= n;
		s01 /= n;
		s10 /= n;
		s11 /= n;
		for (var j = 1; j <= bw; j++)
		{
			var w = 1.0 - ((double)j / (bw + 1));
			var g00 = 0.0;
			var g01 = 0.0;
			var g10 = 0.0;
			var g11 = 0.0;
			for (var i = j; i < n; i++)
			{
				g00 += s0[i] * s0[i - j];
				g01 += s0[i] * s1[i - j];
				g10 += s1[i] * s0[i - j];
				g11 += s1[i] * s1[i - j];
			}

			g00 /= n;
			g01 /= n;
			g10 /= n;
			g11 /= n;
			s00 += w * (g00 + g00);
			s01 += w * (g01 + g10);
			s10 += w * (g10 + g01);
			s11 += w * (g11 + g11);
		}

		var m00 = (i00 * s00) + (i01 * s10);
		var m01 = (i00 * s01) + (i01 * s11);
		var m10 = (i01 * s00) + (i11 * s10);
		var m11 = (i01 * s01) + (i11 * s11);
		var v00 = n * ((m00 * i00) + (m01 * i01));
		var v11 = n * ((m10 * i01) + (m11 * i11));
		var se0 = Math.Sqrt(Math.Max(v00, 0.0));
		var se1 = Math.Sqrt(Math.Max(v11, 0.0));
		var t0 = se0 > 1e-12 ? b0 / se0 : 0.0;
		var t1 = se1 > 1e-12 ? b1 / se1 : 0.0;
		var p0 = TwoSidedP(t0);
		var p1 = TwoSidedP(t1);
		var ssRes = 0.0;
		var ssTot = 0.0;
		var mean = sy / n;
		for (var i = 0; i < n; i++)
		{
			ssRes += s0[i] * s0[i];
			ssTot += (y[i] - mean) * (y[i] - mean);
		}

		var r2 = ssTot > 1e-12 ? 1.0 - (ssRes / ssTot) : 0.0;
		return new RegressionFit(b0, b1, se0, se1, t0, t1, p0, p1, r2);
	}

	/// <summary>Computes the Pearson correlation of two series, each with its own mean.</summary>
	/// <param name="x">The first series.</param>
	/// <param name="y">The second series.</param>
	/// <returns>The correlation, 0 when the denominator is at most 1e-12.</returns>
	public static double PearsonR(IReadOnlyList<double> x, IReadOnlyList<double> y)
	{
		ArgumentNullException.ThrowIfNull(x);
		ArgumentNullException.ThrowIfNull(y);
		var n = x.Count;
		var mx = 0.0;
		var my = 0.0;
		for (var i = 0; i < n; i++)
		{
			mx += x[i];
			my += y[i];
		}

		mx /= n;
		my /= n;
		var sumXx = 0.0;
		var sumYy = 0.0;
		var sumXy = 0.0;
		for (var i = 0; i < n; i++)
		{
			var xm = x[i] - mx;
			var ym = y[i] - my;
			sumXx += xm * xm;
			sumYy += ym * ym;
			sumXy += xm * ym;
		}

		var d = Math.Sqrt(sumXx * sumYy);
		return d > 1e-12 ? sumXy / d : 0.0;
	}

	/// <summary>Computes the lag-1 autocorrelation, pandas <c>Series.autocorr(lag=1)</c>: the Pearson of the
	/// series with itself shifted by one row, each with its own mean.</summary>
	/// <param name="values">The values.</param>
	/// <returns>The lag-1 autocorrelation, 0 below three values or on a zero denominator.</returns>
	public static double Lag1Autocorrelation(IReadOnlyList<double> values)
	{
		ArgumentNullException.ThrowIfNull(values);
		if (values.Count < 3)
		{
			return 0.0;
		}

		var n = values.Count - 1;
		var a = new double[n];
		var b = new double[n];
		for (var i = 0; i < n; i++)
		{
			a[i] = values[i + 1];
			b[i] = values[i];
		}

		return PearsonR(a, b);
	}

	/// <summary>Computes the Quenouille effective n of two AR(1) series:
	/// n * (1 − r1x * r1y) / (1 + r1x * r1y), at least 3, rounded half to even like Python's <c>round</c>.</summary>
	/// <param name="n">The number of pairs.</param>
	/// <param name="r1x">The lag-1 autocorrelation of the predictor.</param>
	/// <param name="r1y">The lag-1 autocorrelation of the outcome.</param>
	/// <returns>The effective n; it can exceed <paramref name="n"/> when the two lag-1 values have opposite
	/// signs (the POC's behaviour).</returns>
	public static int EffectiveN(int n, double r1x, double r1y)
	{
		var denom = 1.0 + (r1x * r1y);
		if (Math.Abs(denom) < 1e-10)
		{
			return n;
		}

		return Math.Max(3, (int)Math.Round(n * (1.0 - (r1x * r1y)) / denom, MidpointRounding.ToEven));
	}

	/// <summary>Computes the Quenouille effective n of two series from their lag-1 autocorrelations.</summary>
	/// <param name="x">The predictor values (the kept pairs, in row order).</param>
	/// <param name="y">The outcome values (the kept pairs, in row order).</param>
	/// <returns>The effective n.</returns>
	public static int EffectiveN(IReadOnlyList<double> x, IReadOnlyList<double> y)
	{
		ArgumentNullException.ThrowIfNull(x);
		ArgumentNullException.ThrowIfNull(y);
		return EffectiveN(x.Count, Lag1Autocorrelation(x), Lag1Autocorrelation(y));
	}

	/// <summary>Computes the Benjamini-Hochberg FDR-adjusted p values with monotonicity enforced, the POC's
	/// <c>bh_correction</c>, returned in input order.</summary>
	/// <param name="p">The raw p values.</param>
	/// <returns>The adjusted p values in input order; empty in, empty out.</returns>
	public static double[] BenjaminiHochberg(IReadOnlyList<double> p)
	{
		ArgumentNullException.ThrowIfNull(p);
		var m = p.Count;
		if (m == 0)
		{
			return [];
		}

		var order = Enumerable.Range(0, m).OrderBy(i => p[i]).ToArray();
		var sorted = new double[m];
		for (var r = 0; r < m; r++)
		{
			sorted[r] = Math.Min(1.0, p[order[r]] * m / (r + 1));
		}

		for (var r = m - 2; r >= 0; r--)
		{
			sorted[r] = Math.Min(sorted[r], sorted[r + 1]);
		}

		var result = new double[m];
		for (var r = 0; r < m; r++)
		{
			result[order[r]] = sorted[r];
		}

		return result;
	}

	private static double ErfSeries(double x)
	{
		var x2 = x * x;
		var acc = 0.0;
		var fk = 25.5;
		for (var k = 0; k < 25; k++)
		{
			acc = 2.0 + (x2 * acc / fk);
			fk -= 1.0;
		}

		return acc * x * Math.Exp(-x2) / SqrtPi;
	}

	private static double ErfcContinuedFraction(double x)
	{
		if (x >= 30.0)
		{
			return 0.0;
		}

		var x2 = x * x;
		var a = 0.0;
		var da = 0.5;
		var p = 1.0;
		var pLast = 0.0;
		var q = da + x2;
		var qLast = 1.0;
		for (var k = 0; k < 50; k++)
		{
			a += da;
			da += 2.0;
			var b = da + x2;
			var t = p;
			p = (b * p) - (a * pLast);
			pLast = t;
			t = q;
			q = (b * q) - (a * qLast);
			qLast = t;
		}

		return p / q * x * Math.Exp(-x2) / SqrtPi;
	}
}
