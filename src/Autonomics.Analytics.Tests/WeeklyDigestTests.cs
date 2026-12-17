using Autonomics.Analytics.Rollups;
using Autonomics.Models;

using Shouldly;

using Xunit;

namespace Autonomics.Analytics.Tests;

public sealed class WeeklyDigestTests
{
	private static readonly DateOnly WMonday = new(2026, 11, 30);

	[Fact]
	public void DigestShouldStaySilentWhenEverySignalIsUnderItsThreshold()
	{
		// Arrange: nine full weeks, every signal flat or under its threshold
		var weeks = new List<WeeklyRollupDto>();
		foreach (var monday in FullMondays(9))
		{
			var weight = monday < new DateOnly(2026, 11, 9) ? 80.0m : 80.5m;
			weeks.Add(Week(monday, hrv: 50m, restingHr: 50m, totalLoad: 100m, weight: weight));
		}

		// Act
		var (digestWeekStart, digest) = WeeklyDigest.Calculate(weeks, []);

		// Assert
		digestWeekStart.ShouldBe(WMonday);
		digest.ShouldBeEmpty();
	}

	[Fact]
	public void HrvShouldFireAtExactlyTenPercent()
	{
		// Arrange / Act: W 55 ms against a 50 ms baseline of two weeks is exactly +10 %
		var weeks = new List<WeeklyRollupDto>
		{
			Week(new DateOnly(2026, 11, 16), hrv: 50m),
			Week(new DateOnly(2026, 11, 23), hrv: 50m),
			Week(WMonday, hrv: 55m),
		};
		var (_, digest) = WeeklyDigest.Calculate(weeks, []);

		// Assert
		var observation = digest.ShouldHaveSingleItem();
		observation.Topic.ShouldBe(DigestTopic.Hrv);
		observation.Text.ShouldBe("HRV averaged 55.0 ms, 10% above the previous 2 weeks (50.0 ms)");
		observation.Value.ShouldBe(55m);
		observation.Baseline.ShouldBe(50m);
	}

	[Fact]
	public void HrvShouldStaySilentAtNinePointEightPercent()
	{
		// Arrange / Act: 4.9 ms on a 50 ms baseline is 9.8 %, under the 10 % threshold
		var (_, digest) = WeeklyDigest.Calculate(FiveWeeks(wHrv: 54.9m), []);

		// Assert
		digest.ShouldBeEmpty();
	}

	[Fact]
	public void HrvShouldSkipWhenTheBaselineMeanIsZero()
	{
		// Arrange / Act: a zero baseline is not a value to compare against
		var (_, digest) = WeeklyDigest.Calculate(FiveWeeks(wHrv: 80m, bHrv: 0m), []);

		// Assert
		digest.ShouldBeEmpty();
	}

	[Fact]
	public void WellnessShouldSkipWhenOnlyOneBaselineWeekHasAValue()
	{
		// Arrange: one baseline week carries a value, the other three are rest weeks
		var weeks = new List<WeeklyRollupDto>
		{
			Week(new DateOnly(2026, 11, 2), hrv: 50m),
			Week(new DateOnly(2026, 11, 9)),
			Week(new DateOnly(2026, 11, 16)),
			Week(new DateOnly(2026, 11, 23)),
			Week(WMonday, hrv: 80m),
		};

		// Act
		var (_, digest) = WeeklyDigest.Calculate(weeks, []);

		// Assert: one baseline value is not a baseline
		digest.ShouldBeEmpty();
	}

	[Fact]
	public void HrvTextShouldCarryTheLoadClauseAndSuppressTheLoadTopic()
	{
		// Arrange / Act / Assert: the load topic never fires next to HRV; its sentence carries the clause
		AssertHrvText(60m, 200m, "HRV averaged 60.0 ms, 20% above the previous 2 weeks (50.0 ms), while total load was 100% higher (200.0 vs 100.0)");
		AssertHrvText(40m, 50m, "HRV averaged 40.0 ms, 20% below the previous 2 weeks (50.0 ms), while total load was 50% lower (50.0 vs 100.0)");
		AssertHrvText(60m, 100m, "HRV averaged 60.0 ms, 20% above the previous 2 weeks (50.0 ms), while total load was 0% unchanged (100.0 vs 100.0)");
	}

	[Fact]
	public void RestingHrShouldFireAtExactlyTwoBpm()
	{
		// Arrange / Act
		var (_, digest) = WeeklyDigest.Calculate(FiveWeeks(wRestingHr: 52m), []);

		// Assert
		var observation = digest.ShouldHaveSingleItem();
		observation.Topic.ShouldBe(DigestTopic.RestingHr);
		observation.Text.ShouldBe("Resting HR averaged 52.0 bpm, 2.0 bpm above the previous 4 weeks (50.0 bpm)");
		observation.Value.ShouldBe(52m);
		observation.Baseline.ShouldBe(50m);
	}

	[Fact]
	public void RestingHrShouldStaySilentAtOnePointNineBpm()
	{
		// Arrange / Act
		var (_, digest) = WeeklyDigest.Calculate(FiveWeeks(wRestingHr: 51.9m), []);

		// Assert
		digest.ShouldBeEmpty();
	}

	[Fact]
	public void LoadShouldFireAtTheRatioBoundaries()
	{
		// Arrange / Act / Assert: 150/100 and 50/100 are exactly the 1.5 and 0.5 boundaries
		AssertLoadText(150m, "Total load 150.0, 50% above the previous 4-week average (100.0)");
		AssertLoadText(50m, "Total load 50.0, 50% below the previous 4-week average (100.0)");
	}

	[Fact]
	public void LoadShouldStaySilentJustInsideTheBoundariesAndAtABaselineOfZero()
	{
		// Arrange / Act / Assert: 1.49 and 0.51 are inside the band; a zero baseline is never judged
		WeeklyDigest.Calculate(FiveWeeks(wLoad: 149m, bLoad: 100m), []).Digest.ShouldBeEmpty();
		WeeklyDigest.Calculate(FiveWeeks(wLoad: 51m, bLoad: 100m), []).Digest.ShouldBeEmpty();
		WeeklyDigest.Calculate(FiveWeeks(wLoad: 500m, bLoad: 0m), []).Digest.ShouldBeEmpty();
	}

	[Theory]
	[InlineData(3)]
	[InlineData(4)]
	public void WellnessNeedsFourDaysWithDataWhileLoadIsAlwaysJudged(int daysWithData)
	{
		// Arrange
		var weeks = new List<WeeklyRollupDto>
		{
			Week(new DateOnly(2026, 11, 2), hrv: 50m, restingHr: 50m, totalLoad: 100m),
			Week(new DateOnly(2026, 11, 9), hrv: 50m, restingHr: 50m, totalLoad: 100m),
			Week(WMonday, hrv: 80m, restingHr: 60m, totalLoad: 200m, daysWithData: daysWithData),
		};

		// Act
		var topics = WeeklyDigest.Calculate(weeks, []).Digest.Select(o => o.Topic).ToList();

		// Assert: with three days no wellness observation fires and only the load is judged;
		// with four the wellness topics fire and the load rides in the HRV sentence
		topics.ShouldBe(daysWithData == 3 ? [DigestTopic.Load] : [DigestTopic.Hrv, DigestTopic.RestingHr]);
	}

	[Fact]
	public void AnEmptyWeekFiresNoSentenceAndIsSkippedAsTheDigestWeek()
	{
		// Arrange: five full weeks with data, then a week with nothing in it (no day, session or body value)
		var weeks = FiveWeeks(wLoad: 100m, bLoad: 100m);
		weeks.Add(Week(new DateOnly(2026, 12, 7), daysWithData: 0));

		// Act
		var (digestWeekStart, digest) = WeeklyDigest.Calculate(weeks, []);

		// Assert: the empty week is skipped; the digest week is the last full week with data, and no "Total load 0.0, 100% below" sentence fires
		digestWeekStart.ShouldBe(WMonday);
		digest.ShouldBeEmpty();
	}

	[Fact]
	public void TheBaselineExcludesAnEmptyWeek()
	{
		// Arrange: W fires HRV; the four full weeks before it include one with nothing in it
		var weeks = new List<WeeklyRollupDto>
		{
			Week(new DateOnly(2026, 10, 26), hrv: 50m),
			Week(new DateOnly(2026, 11, 2), daysWithData: 0),
			Week(new DateOnly(2026, 11, 9), hrv: 50m),
			Week(new DateOnly(2026, 11, 16), hrv: 50m),
			Week(WMonday, hrv: 60m),
		};

		// Act
		var (_, digest) = WeeklyDigest.Calculate(weeks, []);

		// Assert: the empty week is not a baseline week; the baseline is the three weeks with data
		var observation = digest.ShouldHaveSingleItem();
		observation.Text.ShouldBe("HRV averaged 60.0 ms, 20% above the previous 3 weeks (50.0 ms)");
	}

	[Fact]
	public void DigestShouldIgnoreATrailingClippedWeek()
	{
		// Arrange: a clipped week after W must not become the digest week nor leak into the baseline
		var weeks = new List<WeeklyRollupDto>
		{
			Week(new DateOnly(2026, 11, 2), hrv: 50m),
			Week(new DateOnly(2026, 11, 9), hrv: 50m),
			Week(new DateOnly(2026, 11, 16), hrv: 50m),
			Week(new DateOnly(2026, 11, 23), hrv: 50m),
			Week(WMonday, hrv: 60m),
			Week(new DateOnly(2026, 12, 7), hrv: 200m, days: 3),
		};

		// Act
		var (digestWeekStart, digest) = WeeklyDigest.Calculate(weeks, []);

		// Assert
		digestWeekStart.ShouldBe(WMonday);
		var observation = digest.ShouldHaveSingleItem();
		observation.Text.ShouldBe("HRV averaged 60.0 ms, 20% above the previous 4 weeks (50.0 ms)");
	}

	[Fact]
	public void DigestShouldNeverTakeALeadingClippedWeekIntoTheBaseline()
	{
		// Arrange: the clipped week before the baseline weeks is never a baseline week
		var weeks = new List<WeeklyRollupDto>
		{
			Week(new DateOnly(2026, 10, 26), hrv: 100m, days: 3),
			Week(new DateOnly(2026, 11, 2), hrv: 50m),
			Week(new DateOnly(2026, 11, 9), daysWithData: 0, weight: 80m),
			Week(new DateOnly(2026, 11, 16), hrv: 50m),
			Week(new DateOnly(2026, 11, 23), hrv: 50m),
			Week(WMonday, hrv: 60m),
		};

		// Act
		var (digestWeekStart, digest) = WeeklyDigest.Calculate(weeks, []);

		// Assert: the baseline is the four full weeks, one of them without a value
		digestWeekStart.ShouldBe(WMonday);
		var observation = digest.ShouldHaveSingleItem();
		observation.Text.ShouldBe("HRV averaged 60.0 ms, 20% above the previous 4 weeks (50.0 ms)");
	}

	[Fact]
	public void DigestShouldBeNullAndEmptyWithoutAFullWeek()
	{
		// Arrange / Act / Assert
		WeeklyDigest.Calculate([], []).DigestWeekStart.ShouldBeNull();
		WeeklyDigest.Calculate([], []).Digest.ShouldBeEmpty();
		var (clippedWeekStart, clippedDigest) = WeeklyDigest.Calculate([Week(new DateOnly(2026, 11, 2), days: 3), Week(new DateOnly(2026, 11, 9), days: 2)], []);
		clippedWeekStart.ShouldBeNull();
		clippedDigest.ShouldBeEmpty();
	}

	[Fact]
	public void DigestShouldStayEmptyWithOnlyOneBaselineWeek()
	{
		// Arrange / Act: one baseline week is not a baseline; the load pair would fire on two weeks, so only the
		// global gate keeps the digest empty here
		var (digestWeekStart, digest) = WeeklyDigest.Calculate(
			[Week(new DateOnly(2026, 11, 23), hrv: 50m, totalLoad: 100m), Week(WMonday, hrv: 60m, totalLoad: 200m)],
			[]);

		// Assert
		digestWeekStart.ShouldBe(WMonday);
		digest.ShouldBeEmpty();
	}

	[Fact]
	public void WeightShouldFireAtExactlyOneKilogram()
	{
		// Arrange / Act
		var (_, digest) = WeeklyDigest.Calculate(EightWeeks(pWeights: [80m, 80m, 80m, 80m], lWeights: [81m, 81m, 81m, 81m]), []);

		// Assert
		var observation = digest.ShouldHaveSingleItem();
		observation.Topic.ShouldBe(DigestTopic.Weight);
		observation.Text.ShouldBe("Weight averaged 81.00 kg over the last 4 weeks, 1.00 kg above the 4 weeks before (80.00 kg), 0.25 kg/week");
		observation.Value.ShouldBe(81m);
		observation.Baseline.ShouldBe(80m);
	}

	[Fact]
	public void WeightShouldStaySilentBelowOneKilogram()
	{
		// Arrange / Act: the L mean is 80.9975, a 0.9975 kg move
		var (_, digest) = WeeklyDigest.Calculate(EightWeeks(pWeights: [80m, 80m, 80m, 80m], lWeights: [80.99m, 81m, 81m, 81m]), []);

		// Assert
		digest.ShouldBeEmpty();
	}

	[Fact]
	public void WeightShouldStaySilentWithSevenFullWeeks()
	{
		// Arrange: seven full weeks whose last four mean 1.5 kg above their first four, but never reach the
		// eight-week requirement, so the weight topic is never judged
		var weights = new decimal?[] { 79m, 79m, 79m, 80m, 81m, 81m, 81m };
		var weeks = new List<WeeklyRollupDto>();
		foreach (var (monday, weight) in FullMondays(7).Zip(weights))
		{
			weeks.Add(Week(monday, weight: weight));
		}

		// Act
		var (_, digest) = WeeklyDigest.Calculate(weeks, []);

		// Assert
		digest.ShouldBeEmpty();
	}

	[Fact]
	public void WeightShouldStaySilentWithOneReadingInAHalf()
	{
		// Arrange / Act: only one L week carries a weight
		var (_, digest) = WeeklyDigest.Calculate(EightWeeks(pWeights: [80m, 80m, 80m, 80m], lWeights: [81m, null, null, null]), []);

		// Assert
		digest.ShouldBeEmpty();
	}

	[Fact]
	public void WeightTextShouldCarryTheFatFreeClause()
	{
		// Arrange / Act
		var (_, digest) = WeeklyDigest.Calculate(
			EightWeeks(pWeights: [79m, 79.1m, 79m, 79.1m], lWeights: [80m, 80.1m, 80m, 80.3m], pFatFree: [59.6m, 59.7m, 59.6m, 59.82m], lFatFree: [60m, 60.1m, 60m, 60.3m]),
			[]);

		// Assert
		var observation = digest.ShouldHaveSingleItem();
		observation.Topic.ShouldBe(DigestTopic.Weight);
		observation.Text.ShouldBe("Weight averaged 80.10 kg over the last 4 weeks, 1.05 kg above the 4 weeks before (79.05 kg), 0.26 kg/week; fat-free mass +0.42 kg");
		observation.Value.ShouldBe(80.1m);
		observation.Baseline.ShouldBe(79.05m);
	}

	[Fact]
	public void WeightTextShouldDropTheFatFreeClauseWithOneReadingInAHalf()
	{
		// Arrange / Act
		var (_, digest) = WeeklyDigest.Calculate(
			EightWeeks(pWeights: [79m, 79.1m, 79m, 79.1m], lWeights: [80m, 80.1m, 80m, 80.3m], lFatFree: [60m, null, null, null]),
			[]);

		// Assert
		var observation = digest.ShouldHaveSingleItem();
		observation.Text.ShouldBe("Weight averaged 80.10 kg over the last 4 weeks, 1.05 kg above the 4 weeks before (79.05 kg), 0.26 kg/week");
	}

	[Fact]
	public void WeightShouldPrintAFatFreeChangeOfZeroWithoutASign()
	{
		// Arrange / Act
		var (_, digest) = WeeklyDigest.Calculate(
			EightWeeks(pWeights: [79m, 79.1m, 79m, 79.1m], lWeights: [80m, 80.1m, 80m, 80.3m], pFatFree: [60m, 60m, 60m, 60m], lFatFree: [60m, 60m, 60m, 60m]),
			[]);

		// Assert
		var observation = digest.ShouldHaveSingleItem();
		observation.Text.ShouldBe("Weight averaged 80.10 kg over the last 4 weeks, 1.05 kg above the 4 weeks before (79.05 kg), 0.26 kg/week; fat-free mass 0.00 kg");
	}

	[Fact]
	public void WeightShouldPrintABelowChangeAndANegativeFatFreeChange()
	{
		// Arrange / Act
		var (_, digest) = WeeklyDigest.Calculate(
			EightWeeks(pWeights: [80m, 80.1m, 80m, 80.3m], lWeights: [79m, 79.1m, 79m, 79.1m], pFatFree: [60m, 60.1m, 60m, 60.3m], lFatFree: [59.6m, 59.7m, 59.6m, 59.82m]),
			[]);

		// Assert: the rate prints unsigned, the word carries the direction
		var observation = digest.ShouldHaveSingleItem();
		observation.Text.ShouldBe("Weight averaged 79.05 kg over the last 4 weeks, 1.05 kg below the 4 weeks before (80.10 kg), 0.26 kg/week; fat-free mass -0.42 kg");
	}

	[Fact]
	public void LongRunShouldStaySilentWithoutALongRunInW()
	{
		// Arrange / Act
		var (_, digest) = WeeklyDigest.Calculate(FiveWeeks(), [Run(1, new DateOnly(2026, 11, 24), 460m, 130, 20.5m), Run(2, new DateOnly(2026, 11, 17), 465.1m, 132, 21.5m)]);

		// Assert
		digest.ShouldBeEmpty();
	}

	[Fact]
	public void LongRunShouldStaySilentWithOneMatchedBaselineRun()
	{
		// Arrange / Act
		var (_, digest) = WeeklyDigest.Calculate(FiveWeeks(), [Run(1, new DateOnly(2026, 12, 1), 454.5m, 126, 21m), Run(2, new DateOnly(2026, 11, 24), 460m, 130, 20.5m)]);

		// Assert
		digest.ShouldBeEmpty();
	}

	[Fact]
	public void LongRunShouldMatchBaselineRunsOnlyWithinTheDistanceWindow()
	{
		// Arrange / Act: the 12 km and the 28 km runs fall outside 0.75 to 1.25 of the 21 km median
		var (_, withMatches) = WeeklyDigest.Calculate(
			FiveWeeks(),
			[
				Run(1, new DateOnly(2026, 12, 1), 454.5m, 126, 21m),
				Run(2, new DateOnly(2026, 11, 24), 470m, 132, 20.5m),
				Run(3, new DateOnly(2026, 11, 17), 465m, 132, 12m),
				Run(4, new DateOnly(2026, 11, 10), 475m, 134, 21m),
			]);
		var (_, withoutMatches) = WeeklyDigest.Calculate(
			FiveWeeks(),
			[
				Run(1, new DateOnly(2026, 12, 1), 454.5m, 126, 21m),
				Run(2, new DateOnly(2026, 11, 24), 470m, 132, 12m),
				Run(3, new DateOnly(2026, 11, 17), 465m, 132, 28m),
			]);

		// Assert: only the two matched runs are counted, the window excludes the others
		var observation = withMatches.ShouldHaveSingleItem();
		observation.Topic.ShouldBe(DigestTopic.LongRun);
		observation.Text.ShouldBe("Long Z2 run at 7:35/km and 126 bpm, against 7:53/km and 133 bpm over the 2 long runs of the previous 4 weeks: 10% more distance per heartbeat");
		withoutMatches.ShouldBeEmpty();
	}

	[Fact]
	public void LongRunShouldFireAtExactlyFivePercentInBothDirections()
	{
		// Arrange / Act
		var (_, better) = WeeklyDigest.Calculate(
			FiveWeeks(),
			[Run(1, new DateOnly(2026, 12, 1), 450m, 130, 21m), Run(2, new DateOnly(2026, 11, 24), 472.5m, 130, 21m), Run(3, new DateOnly(2026, 11, 17), 472.5m, 130, 21m)]);
		var (_, worse) = WeeklyDigest.Calculate(
			FiveWeeks(),
			[Run(1, new DateOnly(2026, 12, 1), 450m, 130, 21m), Run(2, new DateOnly(2026, 11, 24), 427.5m, 130, 21m), Run(3, new DateOnly(2026, 11, 17), 427.5m, 130, 21m)]);

		// Assert
		var first = better.ShouldHaveSingleItem();
		first.Topic.ShouldBe(DigestTopic.LongRun);
		first.Text.ShouldBe("Long Z2 run at 7:30/km and 130 bpm, against 7:53/km and 130 bpm over the 2 long runs of the previous 4 weeks: 5% more distance per heartbeat");
		first.Value.ShouldBe(1.026m);
		first.Baseline.ShouldBe(0.977m);
		var second = worse.ShouldHaveSingleItem();
		second.Text.ShouldBe("Long Z2 run at 7:30/km and 130 bpm, against 7:08/km and 130 bpm over the 2 long runs of the previous 4 weeks: 5% less distance per heartbeat");
		second.Value.ShouldBe(1.026m);
		second.Baseline.ShouldBe(1.08m);
	}

	[Fact]
	public void LongRunShouldStaySilentAtFourPointNinePercent()
	{
		// Arrange / Act
		var (_, digest) = WeeklyDigest.Calculate(
			FiveWeeks(),
			[Run(1, new DateOnly(2026, 12, 1), 450m, 130, 21m), Run(2, new DateOnly(2026, 11, 24), 472.05m, 130, 21m), Run(3, new DateOnly(2026, 11, 17), 472.05m, 130, 21m)]);

		// Assert
		digest.ShouldBeEmpty();
	}

	[Fact]
	public void LongRunShouldSkipRunsWithoutPaceHrOrDistance()
	{
		// Arrange / Act: the null-HR, null-distance and null-pace runs are skipped, never read as 0
		var (_, digest) = WeeklyDigest.Calculate(
			FiveWeeks(),
			[
				Run(1, new DateOnly(2026, 12, 1), 450m, 130, 21m),
				Run(2, new DateOnly(2026, 12, 2), 450m, null, 21m),
				Run(3, new DateOnly(2026, 12, 3), 450m, 130, null),
				Run(4, new DateOnly(2026, 12, 4), null, 130, 21m),
				Run(5, new DateOnly(2026, 11, 24), 472.5m, 130, 21m),
				Run(6, new DateOnly(2026, 11, 17), 472.5m, null, 21m),
				Run(7, new DateOnly(2026, 11, 10), 472.5m, 130, 21m),
			]);

		// Assert: one usable W run and two matched baseline runs still fire
		var observation = digest.ShouldHaveSingleItem();
		observation.Text.ShouldBe("Long Z2 run at 7:30/km and 130 bpm, against 7:53/km and 130 bpm over the 2 long runs of the previous 4 weeks: 5% more distance per heartbeat");
	}

	[Fact]
	public void LongRunShouldTakeBaselineRunsOnlyFromTheBaselineWeeks()
	{
		// Arrange: a run in the clipped week and one in the full week before the baseline never count
		var weeks = new List<WeeklyRollupDto>
		{
			Week(new DateOnly(2026, 10, 19), days: 3),
			Week(new DateOnly(2026, 10, 26)),
			Week(new DateOnly(2026, 11, 2)),
			Week(new DateOnly(2026, 11, 9)),
			Week(new DateOnly(2026, 11, 16)),
			Week(new DateOnly(2026, 11, 23)),
			Week(WMonday),
		};
		var (_, digest) = WeeklyDigest.Calculate(
			weeks,
			[
				Run(1, new DateOnly(2026, 12, 1), 454.5m, 126, 21m),
				Run(2, new DateOnly(2026, 11, 24), 460.8m, 130, 20.5m),
				Run(3, new DateOnly(2026, 11, 17), 465.1m, 132, 21.5m),
				Run(4, new DateOnly(2026, 10, 20), 500m, 150, 21m),
				Run(5, new DateOnly(2026, 10, 27), 500m, 150, 21m),
			]);

		// Assert
		var observation = digest.ShouldHaveSingleItem();
		observation.Topic.ShouldBe(DigestTopic.LongRun);
		observation.Text.ShouldBe("Long Z2 run at 7:35/km and 126 bpm, against 7:43/km and 131 bpm over the 2 long runs of the previous 4 weeks: 6% more distance per heartbeat");
	}

	[Fact]
	public void LongRunShouldPrintTheMedianOfTwoWeeksRuns()
	{
		// Arrange / Act
		var (_, digest) = WeeklyDigest.Calculate(
			FiveWeeks(),
			[
				Run(1, new DateOnly(2026, 12, 1), 450m, 128, 21m),
				Run(2, new DateOnly(2026, 12, 3), 460m, 132, 21m),
				Run(3, new DateOnly(2026, 11, 24), 480m, 130, 21m),
				Run(4, new DateOnly(2026, 11, 17), 480m, 130, 21m),
			]);

		// Assert
		var observation = digest.ShouldHaveSingleItem();
		observation.Topic.ShouldBe(DigestTopic.LongRun);
		observation.Text.ShouldBe("Long Z2 runs (median of 2) at 7:35/km and 130 bpm, against 8:00/km and 130 bpm over the 2 long runs of the previous 4 weeks: 5% more distance per heartbeat");
		observation.Value.ShouldBe(1.014m);
		observation.Baseline.ShouldBe(0.962m);
	}

	[Fact]
	public void LongRunShouldRoundThePaceOnceToWholeSeconds()
	{
		// Arrange / Act: 459.5 s rounds once to 460 s, 7:40, never 7:60
		var (_, digest) = WeeklyDigest.Calculate(
			FiveWeeks(),
			[Run(1, new DateOnly(2026, 12, 1), 459.5m, 130, 21m), Run(2, new DateOnly(2026, 11, 24), 430m, 130, 21m), Run(3, new DateOnly(2026, 11, 17), 430m, 130, 21m)]);

		// Assert
		var observation = digest.ShouldHaveSingleItem();
		observation.Text.ShouldBe("Long Z2 run at 7:40/km and 130 bpm, against 7:10/km and 130 bpm over the 2 long runs of the previous 4 weeks: 6% less distance per heartbeat");
	}

	[Fact]
	public void DigestShouldListTheObservationsInTopicOrder()
	{
		// Arrange: nine full weeks so the weight topic is judged, with a firing weight trend and a firing long run
		var weeks = new List<WeeklyRollupDto>();
		foreach (var monday in FullMondays(9))
		{
			var weight = monday < new DateOnly(2026, 11, 9) ? 80m : 81m;
			weeks.Add(Week(monday, hrv: 50m, restingHr: 50m, totalLoad: 100m, weight: weight));
		}

		var runs = new[] { Run(1, new DateOnly(2026, 12, 1), 450m, 130, 21m), Run(2, new DateOnly(2026, 11, 24), 472.5m, 130, 21m), Run(3, new DateOnly(2026, 11, 17), 472.5m, 130, 21m) };

		// Act
		var (_, withHrv) = WeeklyDigest.Calculate(weeks.Select((w, i) => i == 8 ? Week(w.WeekStart, hrv: 60m, restingHr: 52m, totalLoad: 200m, weight: 81m) : w).ToList(), runs);
		var (_, withoutHrv) = WeeklyDigest.Calculate(weeks.Select((w, i) => i == 8 ? Week(w.WeekStart, hrv: 50m, restingHr: 52m, totalLoad: 200m, weight: 81m) : w).ToList(), runs);

		// Assert: the load rides in the HRV sentence when HRV fires, and takes its own slot otherwise
		withHrv.Select(o => o.Topic).ShouldBe([DigestTopic.Hrv, DigestTopic.RestingHr, DigestTopic.LongRun, DigestTopic.Weight]);
		withoutHrv.Select(o => o.Topic).ShouldBe([DigestTopic.RestingHr, DigestTopic.Load, DigestTopic.LongRun, DigestTopic.Weight]);
	}

	private static void AssertHrvText(decimal wHrv, decimal wLoad, string expected)
	{
		var weeks = new List<WeeklyRollupDto>
		{
			Week(new DateOnly(2026, 11, 2), hrv: 50m, totalLoad: 100m),
			Week(new DateOnly(2026, 11, 9), hrv: 50m, totalLoad: 100m),
			Week(WMonday, hrv: wHrv, totalLoad: wLoad),
		};
		var observation = WeeklyDigest.Calculate(weeks, []).Digest.ShouldHaveSingleItem();
		observation.Topic.ShouldBe(DigestTopic.Hrv);
		observation.Text.ShouldBe(expected);
	}

	private static void AssertLoadText(decimal wLoad, string expected)
	{
		var observation = WeeklyDigest.Calculate(FiveWeeks(wLoad: wLoad, bLoad: 100m), []).Digest.ShouldHaveSingleItem();
		observation.Topic.ShouldBe(DigestTopic.Load);
		observation.Text.ShouldBe(expected);
		observation.Value.ShouldBe(wLoad);
		observation.Baseline.ShouldBe(100m);
	}

	private static List<WeeklyRollupDto> FiveWeeks(decimal wHrv = 50m, decimal wRestingHr = 50m, decimal wLoad = 0m, decimal bHrv = 50m, decimal bRestingHr = 50m, decimal bLoad = 0m)
	{
		var weeks = new List<WeeklyRollupDto>
		{
			Week(new DateOnly(2026, 11, 2), hrv: bHrv, restingHr: bRestingHr, totalLoad: bLoad),
			Week(new DateOnly(2026, 11, 9), hrv: bHrv, restingHr: bRestingHr, totalLoad: bLoad),
			Week(new DateOnly(2026, 11, 16), hrv: bHrv, restingHr: bRestingHr, totalLoad: bLoad),
			Week(new DateOnly(2026, 11, 23), hrv: bHrv, restingHr: bRestingHr, totalLoad: bLoad),
			Week(WMonday, hrv: wHrv, restingHr: wRestingHr, totalLoad: wLoad)
		};
		return weeks;
	}

	private static List<WeeklyRollupDto> EightWeeks(
		decimal?[] pWeights,
		decimal?[] lWeights,
		decimal?[]? pFatFree = null,
		decimal?[]? lFatFree = null)
	{
		var mondays = FullMondays(8).ToList();
		var weights = pWeights.Concat(lWeights).ToList();
		var fatFree = pFatFree is null && lFatFree is null
			? null
			: (pFatFree ?? Enumerable.Repeat<decimal?>(null, 4)).Concat(lFatFree ?? Enumerable.Repeat<decimal?>(null, 4)).ToList();
		var weeks = new List<WeeklyRollupDto>();
		for (var i = 0; i < mondays.Count; i++)
		{
			weeks.Add(Week(mondays[i], weight: weights[i], fatFree: fatFree?[i]));
		}

		return weeks;
	}

	private static IEnumerable<DateOnly> FullMondays(int count)
	{
		for (var i = count - 1; i >= 0; i--)
		{
			yield return WMonday.AddDays(-7 * i);
		}
	}

	private static WeeklyRollupDto Week(
		DateOnly monday,
		decimal? hrv = null,
		decimal? restingHr = null,
		decimal totalLoad = 0m,
		decimal? weight = null,
		decimal? fatFree = null,
		int days = 7,
		int daysWithData = 7) => new()
		{
			WeekStart = monday,
			From = monday,
			To = monday.AddDays(days - 1),
			Days = days,
			DaysWithData = daysWithData,
			Wellness = new WeeklyWellnessDto { HrvLastNightMs = hrv, RestingHrBpm = restingHr },
			Training = new WeeklyTrainingDto { RunSessions = 0, RunDistanceKm = 0m, RunTimeS = 0m, StrengthSessions = 0, SwimSessions = 0, SwimDistanceM = 0m, TotalLoad = totalLoad },
			Body = new WeeklyBodyDto { WeightKg = weight, FatFreeKg = fatFree },
		};

	private static RunComparisonSessionDto Run(long id, DateOnly date, decimal? paceSPerKm, int? hrBpm, decimal? distanceKm) => new()
	{
		ActivityId = id,
		Date = date,
		TypeKey = "running",
		HrSource = "strap",
		HrSourceFlagged = false,
		AvgPaceSPerKm = paceSPerKm,
		AvgHrBpm = hrBpm,
		DistanceKm = distanceKm,
	};
}
