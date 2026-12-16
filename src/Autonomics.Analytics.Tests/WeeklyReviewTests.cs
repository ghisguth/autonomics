using Autonomics.Analytics.Rollups;
using Autonomics.Models;

using Shouldly;

using Xunit;

namespace Autonomics.Analytics.Tests;

public sealed class WeeklyReviewTests
{
	private static readonly DateOnly WMonday = new(2026, 11, 30);

	[Fact]
	public void ReviewShouldBeNullWhenFewerThanTwoFullNonEmptyWeeks()
	{
		// Arrange: one full week and one clipped week
		var weeks = new List<WeeklyRollupDto>
		{
			Week(new DateOnly(2026, 11, 23), totalLoad: 100m),
			Week(new DateOnly(2026, 11, 30), totalLoad: 200m, days: 3, daysWithData: 3),
		};

		// Act
		var review = WeeklyReview.Calculate(weeks, Sleeps(weeks));

		// Assert
		review.ShouldBeNull();
	}

	[Fact]
	public void ReviewShouldCompareTheLatestFullWeekWithThePriorWeekAndTheBaselineMean()
	{
		// Arrange: seven full weeks; W is the last, the baseline the four full weeks before it
		var weeks = new List<WeeklyRollupDto>
		{
			Week(new DateOnly(2026, 10, 19), hrv: 40m, weight: 80m, totalLoad: 100m, runDistanceKm: 10m, strengthSessions: 1),
			Week(new DateOnly(2026, 10, 26), hrv: 50m, weight: 81m, totalLoad: 200m, runDistanceKm: 20m, strengthSessions: 2),
			Week(new DateOnly(2026, 11, 2), hrv: 60m, weight: 82m, totalLoad: 300m, runDistanceKm: 30m, strengthSessions: 3),
			Week(new DateOnly(2026, 11, 9), hrv: 62m, weight: 82.5m, totalLoad: 320m, runDistanceKm: 32m, strengthSessions: 4),
			Week(new DateOnly(2026, 11, 16), hrv: 64m, weight: 83m, totalLoad: 340m, runDistanceKm: 34m, strengthSessions: 5),
			Week(new DateOnly(2026, 11, 23), hrv: 66m, weight: 83.5m, totalLoad: 360m, runDistanceKm: 36m, strengthSessions: 6),
			Week(WMonday, hrv: 70m, weight: 84m, totalLoad: 500m, runDistanceKm: 40m, strengthSessions: 5),
		};
		var sleeps = new Dictionary<DateOnly, decimal?>
		{
			[new DateOnly(2026, 10, 19)] = 34_000m,
			[new DateOnly(2026, 10, 26)] = 35_000m,
			[new DateOnly(2026, 11, 2)] = 36_000m,
			[new DateOnly(2026, 11, 9)] = 38_000m,
			[new DateOnly(2026, 11, 16)] = 40_000m,
			[new DateOnly(2026, 11, 23)] = 42_000m,
			[WMonday] = 44_000m,
		};

		// Act
		var review = WeeklyReview.Calculate(weeks, sleeps).ShouldNotBeNull();

		// Assert: the window — W the last full week, the baseline the four before it, W never in it
		review.WeekStart.ShouldBe(WMonday);
		review.BaselineWeeks.ShouldBe(4);
		review.Metrics.Select(m => m.Metric).ShouldBe([WeeklyReviewMetric.TotalLoad, WeeklyReviewMetric.RunDistanceKm, WeeklyReviewMetric.StrengthSessions, WeeklyReviewMetric.HrvLastNightMs, WeeklyReviewMetric.SleepS, WeeklyReviewMetric.WeightKg]);

		// Assert: value, change (W minus the prior full week) and mean (of the baseline weeks' present values)
		var load = review.Metrics.Single(m => m.Metric == WeeklyReviewMetric.TotalLoad);
		load.Value.ShouldBe(500m);
		load.Change.ShouldBe(140m);
		load.Mean.ShouldBe(330m);
		var run = review.Metrics.Single(m => m.Metric == WeeklyReviewMetric.RunDistanceKm);
		run.Value.ShouldBe(40m);
		run.Change.ShouldBe(4m);
		run.Mean.ShouldBe(33m);
		var strength = review.Metrics.Single(m => m.Metric == WeeklyReviewMetric.StrengthSessions);
		strength.Value.ShouldBe(5m);
		strength.Change.ShouldBe(-1m);
		strength.Mean.ShouldBe(4.5m);
		var hrv = review.Metrics.Single(m => m.Metric == WeeklyReviewMetric.HrvLastNightMs);
		hrv.Value.ShouldBe(70m);
		hrv.Change.ShouldBe(4m);
		hrv.Mean.ShouldBe(63m);
		var sleep = review.Metrics.Single(m => m.Metric == WeeklyReviewMetric.SleepS);
		sleep.Value.ShouldBe(44_000m);
		sleep.Change.ShouldBe(2_000m);
		sleep.Mean.ShouldBe(39_000m);
		var weight = review.Metrics.Single(m => m.Metric == WeeklyReviewMetric.WeightKg);
		weight.Value.ShouldBe(84m);
		weight.Change.ShouldBe(0.5m);
		weight.Mean.ShouldBe(82.8m);
	}

	[Fact]
	public void ReviewShouldSkipEmptyAndClippedWeeksForWAndTheBaseline()
	{
		// Arrange: full, empty, full, full, clipped — W is the last full week, the baseline the two full weeks before it
		var weeks = new List<WeeklyRollupDto>
		{
			Week(new DateOnly(2026, 11, 2), totalLoad: 100m),
			Week(new DateOnly(2026, 11, 9), daysWithData: 0),
			Week(new DateOnly(2026, 11, 16), totalLoad: 300m),
			Week(new DateOnly(2026, 11, 23), totalLoad: 400m),
			Week(new DateOnly(2026, 11, 30), totalLoad: 500m, days: 3, daysWithData: 3),
		};

		// Act
		var review = WeeklyReview.Calculate(weeks, Sleeps(weeks)).ShouldNotBeNull();

		// Assert
		review.WeekStart.ShouldBe(new DateOnly(2026, 11, 23));
		review.BaselineWeeks.ShouldBe(2);
		var load = review.Metrics.Single(m => m.Metric == WeeklyReviewMetric.TotalLoad);
		load.Change.ShouldBe(100m);
		load.Mean.ShouldBe(200m);
	}

	[Fact]
	public void SleepShouldDivideByTheNightsThatHaveSleepNotByDaysWithData()
	{
		// Arrange: two full weeks; W has seven days with rows, only five of them with sleep
		var wellness = new List<WellnessDay>();
		for (var i = 0; i < 7; i++)
		{
			wellness.Add(new WellnessDay { Date = new DateOnly(2026, 11, 16).AddDays(i), SleepS = 42_000m });
			wellness.Add(new WellnessDay { Date = new DateOnly(2026, 11, 23).AddDays(i), SleepS = i < 5 ? 50_400m : null, Steps = 8000m });
		}

		// Act
		var response = WeeklyRollups.Calculate(new DateOnly(2026, 11, 16), new DateOnly(2026, 11, 29), wellness, [], [], []);

		// Assert: 252 000 s over five nights, not over the seven days with data
		var sleep = response.Review.ShouldNotBeNull().Metrics.Single(m => m.Metric == WeeklyReviewMetric.SleepS);
		sleep.Value.ShouldBe(50_400m);
		sleep.Change.ShouldBe(8_400m);
	}

	[Fact]
	public void SleepShouldBeNullWhenNoDayHasSleep()
	{
		// Arrange: two full weeks whose days have steps but no sleep
		var wellness = new List<WellnessDay>();
		for (var i = 0; i < 14; i++)
		{
			wellness.Add(new WellnessDay { Date = new DateOnly(2026, 11, 16).AddDays(i), Steps = 8000m });
		}

		// Act
		var response = WeeklyRollups.Calculate(new DateOnly(2026, 11, 16), new DateOnly(2026, 11, 29), wellness, [], [], []);

		// Assert
		var sleep = response.Review.ShouldNotBeNull().Metrics.Single(m => m.Metric == WeeklyReviewMetric.SleepS);
		sleep.Value.ShouldBeNull();
		sleep.Change.ShouldBeNull();
		sleep.Mean.ShouldBeNull();
	}

	[Fact]
	public void SleepMeanShouldBeTheMeanOfWeeklyNightlyMeansNeverPooledNights()
	{
		// Arrange: W with 7 nights of 42 000 s; the baseline weeks with 1, 2 and 3 nights
		var wellness = new List<WellnessDay>();
		for (var i = 0; i < 1; i++)
		{
			wellness.Add(new WellnessDay { Date = new DateOnly(2026, 11, 2).AddDays(i), SleepS = 60_000m });
		}

		for (var i = 0; i < 2; i++)
		{
			wellness.Add(new WellnessDay { Date = new DateOnly(2026, 11, 9).AddDays(i), SleepS = 30_000m });
		}

		for (var i = 0; i < 3; i++)
		{
			wellness.Add(new WellnessDay { Date = new DateOnly(2026, 11, 16).AddDays(i), SleepS = 36_000m });
		}

		for (var i = 0; i < 7; i++)
		{
			wellness.Add(new WellnessDay { Date = new DateOnly(2026, 11, 23).AddDays(i), SleepS = 42_000m });
		}

		// Act
		var response = WeeklyRollups.Calculate(new DateOnly(2026, 11, 2), new DateOnly(2026, 11, 29), wellness, [], [], []);

		// Assert: (60 000 + 30 000 + 36 000) / 3 = 42 000; pooling the six nights would give 38 000
		var sleep = response.Review.ShouldNotBeNull().Metrics.Single(m => m.Metric == WeeklyReviewMetric.SleepS);
		sleep.Mean.ShouldBe(42_000m);
	}

	[Fact]
	public void ReviewShouldRoundAwayFromZero()
	{
		// Arrange: W 10.25 over a prior 20.5, and a fractional nightly sleep
		var weeks = new List<WeeklyRollupDto>
		{
			Week(new DateOnly(2026, 11, 23), totalLoad: 20.5m),
			Week(WMonday, totalLoad: 10.25m),
		};
		var sleeps = new Dictionary<DateOnly, decimal?> { [new DateOnly(2026, 11, 23)] = 50_400.5m, [WMonday] = 50_401.5m };

		// Act
		var review = WeeklyReview.Calculate(weeks, sleeps).ShouldNotBeNull();

		// Assert
		var load = review.Metrics.Single(m => m.Metric == WeeklyReviewMetric.TotalLoad);
		load.Value.ShouldBe(10.3m);
		load.Change.ShouldBe(-10.3m);
		load.Mean.ShouldBe(20.5m);
		review.Metrics.Single(m => m.Metric == WeeklyReviewMetric.SleepS).Value.ShouldBe(50_402m);
	}

	[Fact]
	public void MetricShouldBeNullWhenNoWeekHasTheValueAndChangeNeedsBothWeeks()
	{
		// Arrange: two full weeks; W has HRV and weight, the prior has neither, no week has sleep
		var weeks = new List<WeeklyRollupDto>
		{
			Week(new DateOnly(2026, 11, 23)),
			Week(WMonday, hrv: 70m, weight: 84m),
		};
		var sleeps = new Dictionary<DateOnly, decimal?> { [new DateOnly(2026, 11, 23)] = null, [WMonday] = null };

		// Act
		var review = WeeklyReview.Calculate(weeks, sleeps).ShouldNotBeNull();

		// Assert: HRV — value present, change null (the prior has none), mean null (the baseline has none)
		var hrv = review.Metrics.Single(m => m.Metric == WeeklyReviewMetric.HrvLastNightMs);
		hrv.Value.ShouldBe(70m);
		hrv.Change.ShouldBeNull();
		hrv.Mean.ShouldBeNull();
		var sleep = review.Metrics.Single(m => m.Metric == WeeklyReviewMetric.SleepS);
		sleep.Value.ShouldBeNull();
		sleep.Change.ShouldBeNull();
		sleep.Mean.ShouldBeNull();
		var weight = review.Metrics.Single(m => m.Metric == WeeklyReviewMetric.WeightKg);
		weight.Value.ShouldBe(84m);
		weight.Change.ShouldBeNull();
		weight.Mean.ShouldBeNull();
		var load = review.Metrics.Single(m => m.Metric == WeeklyReviewMetric.TotalLoad);
		load.Value.ShouldBe(0m);
		load.Change.ShouldBe(0m);
		load.Mean.ShouldBe(0m);
	}

	private static WeeklyRollupDto Week(
		DateOnly monday,
		decimal? hrv = null,
		decimal? weight = null,
		decimal totalLoad = 0m,
		decimal runDistanceKm = 0m,
		int strengthSessions = 0,
		int days = 7,
		int daysWithData = 7) => new()
		{
			WeekStart = monday,
			From = monday,
			To = monday.AddDays(days - 1),
			Days = days,
			DaysWithData = daysWithData,
			Wellness = new WeeklyWellnessDto { HrvLastNightMs = hrv },
			Training = new WeeklyTrainingDto { RunSessions = 0, RunDistanceKm = runDistanceKm, RunTimeS = 0m, StrengthSessions = strengthSessions, SwimSessions = 0, SwimDistanceM = 0m, TotalLoad = totalLoad },
			Body = new WeeklyBodyDto { WeightKg = weight },
		};

	private static Dictionary<DateOnly, decimal?> Sleeps(IEnumerable<WeeklyRollupDto> weeks) => weeks.ToDictionary(w => w.WeekStart, _ => (decimal?)null);
}
