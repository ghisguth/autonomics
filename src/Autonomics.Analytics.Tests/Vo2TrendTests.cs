using Autonomics.Models;

using Shouldly;

using Xunit;

namespace Autonomics.Analytics.Tests;

/// <summary>
/// The goldens (means, slopes, phases of scenarios A and B) come from the POC's own phase functions: <c>merge_phases</c> and
/// <c>absorb_micro_phases</c> copied verbatim from <c>analyze_vo2.py</c> :28-61, and the rolling mean, diff, sign grouping and phase typing of
/// :122-167 run in float64 on a dense calendar (the script is in the task report). The +-0.5 boundary cases are derived by hand.
/// </summary>
public sealed class Vo2TrendTests
{
	private const double Tolerance = 1e-9;

	private static readonly DateOnly Start = new(2026, 3, 1);

	private static readonly double[] GoldenAMeans =
	[
		48.0, 48.0, 48.0, 48.0, 48.0, 48.0,
		48.0, 48.0, 48.0, 48.0, 48.04545454545455, 48.083333333333336,
		48.15384615384615, 48.214285714285715, 48.3, 48.375, 48.470588235294116, 48.55555555555556,
		48.6578947368421, 48.75, 48.84761904761905, 48.95, 49.05652173913043, 49.166666666666664,
		49.28, 49.38461538461539, 49.5, 49.607142857142854, 49.785714285714285, 49.964285714285715,
		50.160714285714285, 50.357142857142854, 50.57142857142857, 50.785714285714285, 51.017857142857146, 51.25,
		51.5, 51.75, 52.0, 52.25, 52.482142857142854, 52.714285714285715,
		52.92857142857143, 53.142857142857146, 53.339285714285715, 53.535714285714285, 53.714285714285715, 53.892857142857146,
		54.06071428571429, 54.21785714285714, 54.364285714285714, 54.5, 54.625, 54.75,
		54.857142857142854, 54.94642857142857, 55.017857142857146, 55.07142857142857, 55.107142857142854, 55.125,
		55.125, 55.107142857142854, 55.07142857142857, 55.017857142857146, 54.94642857142857, 54.857142857142854,
		54.75, 54.625, 54.5, 54.357142857142854, 54.214285714285715, 54.05357142857143,
		53.892857142857146, 53.714285714285715, 53.535714285714285, 53.357142857142854, 53.17857142857143, 53.0,
		52.82142857142857, 52.642857142857146,
	];

	private static readonly double[] GoldenASlopes =
	[
		0.0, 0.0, 0.0, 0.0, 0.0, 0.0,
		0.0, 0.0, 0.0, 0.0, 0.045454545454546746, 0.037878787878788955,
		0.0705128205128176, 0.060439560439562, 0.08571428571428186, 0.07500000000000284, 0.09558823529411598, 0.08496732026144116,
		0.10233918128654551, 0.09210526315789735, 0.09761904761904816, 0.10238095238095468, 0.10652173913042873, 0.11014492753623273,
		0.11333333333333684, 0.10461538461538566, 0.1153846153846132, 0.1071428571428541, 0.1785714285714306, 0.1785714285714306,
		0.1964285714285694, 0.1964285714285694, 0.2142857142857153, 0.2142857142857153, 0.2321428571428612, 0.2321428571428541,
		0.25, 0.25, 0.25, 0.25, 0.2321428571428541, 0.2321428571428612,
		0.2142857142857153, 0.2142857142857153, 0.1964285714285694, 0.1964285714285694, 0.1785714285714306, 0.1785714285714306,
		0.16785714285714448, 0.15714285714285126, 0.14642857142857224, 0.13571428571428612, 0.125, 0.125,
		0.1071428571428541, 0.0892857142857153, 0.0714285714285765, 0.053571428571423496, 0.0357142857142847, 0.017857142857145902,
		0.0, -0.017857142857145902, -0.0357142857142847, -0.053571428571423496, -0.0714285714285765, -0.0892857142857153,
		-0.1071428571428541, -0.125, -0.125, -0.1428571428571459, -0.1428571428571388, -0.1607142857142847,
		-0.1607142857142847, -0.1785714285714306, -0.1785714285714306, -0.1785714285714306, -0.1785714285714235, -0.1785714285714306,
		-0.1785714285714306, -0.1785714285714235,
	];

	private static readonly double[] GoldenBMeans =
	[
		51.0, 50.5, 50.166666666666664, 50.125, 50.3, 50.25,
		50.357142857142854, 50.3125, 50.166666666666664, 50.1, 49.95454545454545, 49.833333333333336,
		49.69230769230769, 49.642857142857146, 49.666666666666664, 49.6875, 49.6764705882353, 49.72222222222222,
		49.81578947368421, 49.95, 50.095238095238095, 50.20454545454545, 50.28260869565217, 50.395833333333336,
	];

	private static readonly double[] GoldenBSlopes =
	[
		0.0, -0.5, -0.3333333333333357, -0.0416666666666643, 0.17499999999999716, -0.04999999999999716,
		0.1071428571428541, -0.0446428571428541, -0.1458333333333357, -0.06666666666666288, -0.14545454545454817, -0.12121212121211755,
		-0.1410256410256423, -0.0494505494505475, 0.023809523809518396, 0.020833333333335702, -0.011029411764702957, 0.04575163398692439,
		0.09356725146199096, 0.13421052631579045, 0.14523809523809206, 0.10930735930735835, 0.0780632411067188, 0.11322463768116364,
	];

	private static readonly double[] GoldenBInput =
	[
		51.0, 50.0, 49.5, 50.0, 51.0, 50.0,
		51.0, 50.0, 49.0, 49.5, 48.5, 48.5,
		48.0, 49.0, 50.0, 50.0, 49.5, 50.5,
		51.5, 52.5, 53.0, 52.5, 52.0, 53.0,
	];

	[Fact]
	public void CalculateShouldMatchThePocOnAGappedRiseAndFall()
	{
		// Arrange
		var readings = ScenarioA();

		// Act
		var result = Vo2Trend.Calculate(readings)!;

		// Assert
		result.Days.Count.ShouldBe(80);
		for (var i = 0; i < 80; i++)
		{
			result.Days[i].Date.ShouldBe(Start.AddDays(i));
			((double)result.Days[i].RollingMean).ShouldBe(GoldenAMeans[i], Tolerance);
			((double)result.Days[i].Slope).ShouldBe(GoldenASlopes[i], Tolerance);
		}

		result.Phases.Select(p => (p.Kind, p.Start, p.End)).ToList().ShouldBe(
		[
			(Vo2PhaseKind.Plateau, Start, Start.AddDays(9)),
			(Vo2PhaseKind.Improvement, Start.AddDays(10), Start.AddDays(60)),
			(Vo2PhaseKind.Decline, Start.AddDays(61), Start.AddDays(79)),
		]);
		result.Phases[0].StartMean.ShouldBe(48m);
		((double)result.Phases[1].StartMean).ShouldBe(48.04545454545455, Tolerance);
		((double)result.Phases[1].EndMean).ShouldBe(55.125, Tolerance);
		((double)result.Phases[2].EndMean).ShouldBe(52.642857142857146, Tolerance);
		((double)result.Phases[0].LoadAerobicHighAvg!.Value).ShouldBe(104.5, Tolerance);
		((double)result.Phases[0].LoadAerobicLowAvg!.Value).ShouldBe(52.166666666666664, Tolerance);
		((double)result.Phases[0].StressAvg!.Value).ShouldBe(32.0, Tolerance);
		result.Phases[0].HrvLastNightMsAvg.ShouldBeNull();
		((double)result.Phases[1].LoadAerobicHighAvg!.Value).ShouldBe(135.0, Tolerance);
		((double)result.Phases[1].StressAvg!.Value).ShouldBe(31.96078431372549, Tolerance);
		((double)result.Phases[1].HrvLastNightMsAvg!.Value).ShouldBe(61.516129032258064, Tolerance);
		((double)result.Phases[2].StressAvg!.Value).ShouldBe(32.10526315789474, Tolerance);
		((double)result.Phases[2].HrvLastNightMsAvg!.Value).ShouldBe(61.578947368421055, Tolerance);
	}

	[Fact]
	public void CalculateShouldAbsorbAThreeDayPhaseIntoItsLeftNeighbourOnATie()
	{
		// Arrange: before absorption the series splits plateau 0-6, decline 7-13, plateau 14-16 (3 days), improvement 17-23.
		var readings = GoldenBInput.Select((v, i) => new Vo2Reading { Date = Start.AddDays(i), Vo2Max = (decimal)v, StressAvg = 30m + i }).ToList();

		// Act
		var result = Vo2Trend.Calculate(readings)!;

		// Assert
		for (var i = 0; i < 24; i++)
		{
			((double)result.Days[i].RollingMean).ShouldBe(GoldenBMeans[i], Tolerance);
			((double)result.Days[i].Slope).ShouldBe(GoldenBSlopes[i], Tolerance);
		}

		result.Phases.Select(p => (p.Kind, p.Start, p.End)).ToList().ShouldBe(
		[
			(Vo2PhaseKind.Plateau, Start, Start.AddDays(6)),
			(Vo2PhaseKind.Decline, Start.AddDays(7), Start.AddDays(16)),
			(Vo2PhaseKind.Improvement, Start.AddDays(17), Start.AddDays(23)),
		]);
		((double)result.Phases[1].StressAvg!.Value).ShouldBe(41.5, Tolerance);
		((double)result.Phases[2].EndMean).ShouldBe(50.395833333333336, Tolerance);
		result.Phases[2].LoadAerobicHighAvg.ShouldBeNull();
	}

	[Fact]
	public void CalculateShouldAbsorbAFourDayPhaseIntoItsLeftNeighbourOnATie()
	{
		// Arrange: before absorption the series splits plateau 0-7, improvement 8-16, plateau 17-20 (4 days), decline 21-29; the neighbours are 9 days each.
		double[] values = [49.5, 50.5, 50.0, 50.0, 49.5, 50.5, 49.5, 49.5, 50.0, 50.5, 51.5, 50.5, 51.5, 51.5, 51.5, 51.0, 51.0, 50.0, 50.5, 50.0, 50.5, 50.0, 50.0, 49.0, 48.0, 47.5, 47.0, 46.0, 46.0, 47.0];
		var readings = values.Select((v, i) => new Vo2Reading { Date = Start.AddDays(i), Vo2Max = (decimal)v }).ToList();

		// Act
		var phases = Vo2Trend.Calculate(readings)!.Phases;

		// Assert
		phases.Select(p => (p.Kind, p.Start, p.End)).ToList().ShouldBe(
		[
			(Vo2PhaseKind.Plateau, Start, Start.AddDays(7)),
			(Vo2PhaseKind.Improvement, Start.AddDays(8), Start.AddDays(20)),
			(Vo2PhaseKind.Decline, Start.AddDays(21), Start.AddDays(29)),
		]);
		((double)phases[1].StartMean).ShouldBe(49.888888888888886, Tolerance);
		((double)phases[1].EndMean).ShouldBe(50.42857142857143, Tolerance);
		((double)phases[2].StartMean).ShouldBe(50.40909090909091, Tolerance);
	}

	[Fact]
	public void CalculateShouldKeepAFiveDayPhaseBetweenUnequalNeighbours()
	{
		// Arrange: plateau 0-5, improvement 6-16, plateau 17-21 (5 days, not absorbed), decline 22-29.
		double[] values = [50.0, 50.5, 50.5, 49.5, 50.0, 49.5, 50.5, 50.5, 51.5, 51.0, 52.0, 52.0, 52.0, 52.0, 52.5, 52.0, 51.5, 51.0, 50.5, 51.5, 50.5, 51.0, 50.0, 49.0, 48.0, 48.0, 47.0, 46.5, 45.5, 46.0];
		var readings = values.Select((v, i) => new Vo2Reading { Date = Start.AddDays(i), Vo2Max = (decimal)v }).ToList();

		// Act
		var phases = Vo2Trend.Calculate(readings)!.Phases;

		// Assert
		phases.Select(p => (p.Kind, p.Start, p.End)).ToList().ShouldBe(
		[
			(Vo2PhaseKind.Plateau, Start, Start.AddDays(5)),
			(Vo2PhaseKind.Improvement, Start.AddDays(6), Start.AddDays(16)),
			(Vo2PhaseKind.Plateau, Start.AddDays(17), Start.AddDays(21)),
			(Vo2PhaseKind.Decline, Start.AddDays(22), Start.AddDays(29)),
		]);
		((double)phases[2].StartMean).ShouldBe(51.02777777777778, Tolerance);
		((double)phases[3].EndMean).ShouldBe(50.05357142857143, Tolerance);
	}

	[Theory]
	[InlineData(15, 51, Vo2PhaseKind.Improvement)]
	[InlineData(14, 51, Vo2PhaseKind.Plateau)]
	[InlineData(15, 49, Vo2PhaseKind.Decline)]
	[InlineData(14, 49, Vo2PhaseKind.Plateau)]
	public void CalculateShouldCountAChangeOfExactlyHalfAPointAsAPhase(int stepDays, int stepValue, Vo2PhaseKind expected)
	{
		// Arrange: 28 days of 50, then stepDays days at stepValue; the 28-day mean then moves by (stepDays - 1) / 28 over the run (exactly 0.5 for 15 days).
		var values = Enumerable.Repeat(50m, 28).Concat(Enumerable.Repeat((decimal)stepValue, stepDays)).Concat(Enumerable.Repeat(50m, 13)).ToList();
		var readings = values.Select((v, i) => new Vo2Reading { Date = Start.AddDays(i), Vo2Max = v }).ToList();

		// Act
		var result = Vo2Trend.Calculate(readings)!;

		// Assert: a run of 14 days is 13/28 = 0.4643 and stays in the surrounding plateau; a run of 15 is exactly 0.5.
		var phase = result.Phases.Single(p => p.Start <= Start.AddDays(28) && p.End >= Start.AddDays(28));
		phase.Kind.ShouldBe(expected);
		if (expected != Vo2PhaseKind.Plateau)
		{
			(phase.Start, phase.End).ShouldBe((Start.AddDays(28), Start.AddDays(27 + stepDays)));
			Math.Abs(phase.Change).ShouldBe(0.5m);
		}
	}

	[Fact]
	public void CalculateShouldInterpolateAGapByCalendarDayAndKeepMeasuredValues()
	{
		// Arrange: a reading on day 0 and day 4, nothing between (rows exist without a value on days 1-3).
		var readings = new List<Vo2Reading>
		{
			new() { Date = Start, Vo2Max = 50m },
			new() { Date = Start.AddDays(1) },
			new() { Date = Start.AddDays(4), Vo2Max = 54m },
		};

		// Act
		var result = Vo2Trend.Calculate(readings)!;

		// Assert
		result.Days.Select(d => d.Measured).ToList().ShouldBe([50m, null, null, null, 54m]);
		result.Days.Select(d => d.RollingMean).ToList().ShouldBe([50m, 50.5m, 51m, 51.5m, 52m]);
	}

	[Fact]
	public void CalculateShouldNotFillBeforeTheFirstOrAfterTheLastReading()
	{
		// Arrange: rows from day 0 to day 9 carry other values, but VO2 only on days 2 to 4.
		var readings = Enumerable.Range(0, 10)
			.Select(i => new Vo2Reading { Date = Start.AddDays(i), Vo2Max = i is >= 2 and <= 4 ? 50m + i : null, StressAvg = 20m })
			.ToList();

		// Act
		var result = Vo2Trend.Calculate(readings)!;

		// Assert
		result.Days.Select(d => d.Date).ToList().ShouldBe([Start.AddDays(2), Start.AddDays(3), Start.AddDays(4)]);
		result.Days.Select(d => d.Measured).ToList().ShouldBe([52m, 53m, 54m]);
	}

	[Fact]
	public void CalculateShouldReturnNullWithoutAnyReading()
	{
		// Arrange / Act / Assert
		Vo2Trend.Calculate([]).ShouldBeNull();
		Vo2Trend.Calculate([new Vo2Reading { Date = Start, StressAvg = 30m }]).ShouldBeNull();
	}

	[Fact]
	public void CalculateShouldGiveASingleReadingOnePlateauDay()
	{
		// Arrange / Act
		var result = Vo2Trend.Calculate([new Vo2Reading { Date = Start, Vo2Max = 51.5m, StressAvg = 28m }])!;

		// Assert
		result.Days.Single().RollingMean.ShouldBe(51.5m);
		result.Days.Single().Slope.ShouldBe(0m);
		var phase = result.Phases.Single();
		(phase.Kind, phase.Start, phase.End, phase.StressAvg, phase.HrvLastNightMsAvg).ShouldBe((Vo2PhaseKind.Plateau, Start, Start, 28m, null));
	}

	[Fact]
	public void CalculateShouldSkipNullsInPhaseAnnotations()
	{
		// Arrange: one phase over 3 days; the stress is missing on the middle day, the HRV on every day.
		var readings = new List<Vo2Reading>
		{
			new() { Date = Start, Vo2Max = 50m, StressAvg = 20m, LoadAerobicHigh = 10m },
			new() { Date = Start.AddDays(1), Vo2Max = 50m, StressAvg = null, LoadAerobicHigh = null },
			new() { Date = Start.AddDays(2), Vo2Max = 50m, StressAvg = 40m, LoadAerobicHigh = 30m },
		};

		// Act
		var phase = Vo2Trend.Calculate(readings)!.Phases.Single();

		// Assert
		phase.StressAvg.ShouldBe(30m);
		phase.LoadAerobicHighAvg.ShouldBe(20m);
		phase.LoadAerobicLowAvg.ShouldBeNull();
		phase.HrvLastNightMsAvg.ShouldBeNull();
	}

	[Fact]
	public void BuildShouldRoundOnOutputOnlyAndFilterDaysButKeepOverlappingPhasesWhole()
	{
		// Arrange: scenario A, asked for days 55 to 65 only.
		var from = Start.AddDays(55);
		var to = Start.AddDays(65);

		// Act
		var dto = Vo2Trend.Build(ScenarioA(), from, to)!;

		// Assert
		dto.Days.Count.ShouldBe(11);
		dto.Days[0].Date.ShouldBe(from);
		dto.Days[^1].Date.ShouldBe(to);
		dto.Days.ShouldAllBe(d => d.RollingMean == Math.Round(d.RollingMean, 2) && d.Slope == Math.Round(d.Slope, 4));
		dto.Days[0].RollingMean.ShouldBe(54.95m);
		dto.Days[0].Slope.ShouldBe(0.0893m);
		dto.Days[0].Vo2Max.ShouldBe(55.0m);
		dto.Phases.Select(p => (p.Kind, p.Start, p.End, p.Days)).ToList().ShouldBe(
		[
			(Vo2PhaseKind.Improvement, Start.AddDays(10), Start.AddDays(60), 51),
			(Vo2PhaseKind.Decline, Start.AddDays(61), Start.AddDays(79), 19),
		]);
		dto.Phases[0].StartMean.ShouldBe(48.05m);
		dto.Phases[0].EndMean.ShouldBe(55.13m);
		dto.Phases[0].Change.ShouldBe(7.08m);
		dto.Phases[0].StressAvg.ShouldBe(31.96m);
		dto.Phases[0].HrvLastNightMsAvg.ShouldBe(61.52m);
	}

	[Fact]
	public void BuildShouldRoundMidpointsAwayFromZero()
	{
		// Arrange: two days, 50 and 50.25: the second mean is 50.125 and the change 0.125, both exact midpoints.
		var readings = new List<Vo2Reading>
		{
			new() { Date = Start, Vo2Max = 50.0m },
			new() { Date = Start.AddDays(1), Vo2Max = 50.25m },
		};

		// Act
		var dto = Vo2Trend.Build(readings, Start, Start.AddDays(1))!;

		// Assert
		dto.Days.Select(d => d.RollingMean).ToList().ShouldBe([50m, 50.13m]);
		dto.Days[1].Slope.ShouldBe(0.125m);
		var phase = dto.Phases.Single();
		(phase.StartMean, phase.EndMean, phase.Change).ShouldBe((50m, 50.13m, 0.13m));
	}

	[Fact]
	public void BuildShouldReturnAnEmptyTrendWhenTheRangeLiesOutsideTheReadings()
	{
		// Arrange / Act
		var dto = Vo2Trend.Build(ScenarioA(), Start.AddDays(200), Start.AddDays(210))!;

		// Assert
		dto.Days.ShouldBeEmpty();
		dto.Phases.ShouldBeEmpty();
	}

	// The invented scenario of the goldens: 48 flat, a staircase up to 55.5, flat, a staircase down; days 20-23 have a row but no reading.
	private static List<Vo2Reading> ScenarioA()
	{
		var readings = new List<Vo2Reading>();
		var v = 48.0m;
		for (var d = 0; d < 80; d++)
		{
			if (d < 10)
			{
				v = 48.0m;
			}
			else if (d < 40)
			{
				v = 48.0m + (0.5m * (((d - 10) / 2) + 1));
			}
			else if (d is >= 55 and < 75)
			{
				v = 55.5m - (0.5m * (((d - 55) / 2) + 1));
			}

			readings.Add(new Vo2Reading
			{
				Date = Start.AddDays(d),
				Vo2Max = d is >= 20 and <= 23 ? null : v,
				LoadAerobicHigh = 100m + d,
				LoadAerobicLow = d % 3 == 0 ? null : 50m + (d % 7),
				StressAvg = 30m + (d % 5),
				HrvLastNightMs = d < 30 ? null : 60m + (d % 4),
			});
		}

		return readings;
	}
}
