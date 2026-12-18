using Autonomics.Controllers;
using Autonomics.Models;

using Shouldly;

using Xunit;

namespace Autonomics.Tests.Controllers;

public sealed class WellnessMetricsTests
{
	[Fact]
	public void KeysShouldBeTheCamelCaseNamesOfEveryDtoMemberExceptDateSortedOrdinally()
	{
		// Arrange
		var expected = typeof(DailyWellnessDto).GetProperties().Select(p => char.ToLowerInvariant(p.Name[0]) + p.Name[1..]).Where(n => n != "date").Order(StringComparer.Ordinal).ToList();

		// Act / Assert
		WellnessMetrics.Keys.ToList().ShouldBe(expected);
	}

	[Fact]
	public void SelectShouldKeepExactlyTheNamedMemberForEveryKey()
	{
		// Arrange: every member of the full day carries a value
		var properties = typeof(DailyWellnessDto).GetProperties().Where(p => p.Name != nameof(DailyWellnessDto.Date)).ToList();
		var full = Full();

		foreach (var key in WellnessMetrics.Keys)
		{
			// Act
			var selected = WellnessMetrics.Select(full, new HashSet<string>([key], StringComparer.Ordinal));

			// Assert
			selected.Date.ShouldBe(full.Date);
			var kept = properties.Where(p => p.GetValue(selected) is not null).Select(p => char.ToLowerInvariant(p.Name[0]) + p.Name[1..]).ToList();
			kept.ShouldBe([key]);
			var property = properties.Single(p => char.ToLowerInvariant(p.Name[0]) + p.Name[1..] == key);
			property.GetValue(selected).ShouldBe(property.GetValue(full));
		}
	}

	[Theory]
	[InlineData(null, "*", "")]
	[InlineData("", "*", "")]
	[InlineData("steps", "steps", "")]
	[InlineData("steps,acwr,steps", "acwr,steps", "")]
	[InlineData("steps,,bogus,Acwr", "steps", "bogus,Acwr")]
	[InlineData("date", "", "date")]
	public void ParseShouldSplitCommasDropEmptyPartsAndReportUnknownKeys(string? raw, string selected, string unknown)
	{
		// Arrange
		ArgumentNullException.ThrowIfNull(selected);
		ArgumentNullException.ThrowIfNull(unknown);
		string[] input = raw is null ? [] : [raw];

		// Act
		(var parsedSelected, var parsedUnknown) = WellnessMetrics.Parse(input);

		// Assert: no token at all means every key ('*')
		parsedSelected.ShouldBe(selected == "*" ? WellnessMetrics.Keys : selected.Length == 0 ? [] : selected.Split(','));
		parsedUnknown.ShouldBe(unknown.Length == 0 ? [] : unknown.Split(','));
	}

	private static DailyWellnessDto Full() => new()
	{
		Date = new DateOnly(2026, 12, 7),
		BpSystolic = 1,
		BpDiastolic = 2,
		RestingHrBpm = 3,
		MaxHrBpm = 4,
		Spo2AvgPercent = 5,
		Spo2LowestPercent = 6,
		Spo2SleepAvgPercent = 7,
		RespirationWakingAvg = 8,
		RespirationSleepAvg = 9,
		ReadinessScore = 10,
		RecoveryTimeH = 11,
		HrvLastNightMs = 12,
		Hrv7dAvgMs = 13,
		HrvStatus = "BALANCED",
		SleepScore = 14,
		SleepS = 15,
		SleepDeepPercent = 16,
		SleepRemPercent = 17,
		SleepStressAvg = 18,
		StressAvg = 19,
		BodyBatteryCharged = 20,
		BodyBatteryDrained = 21,
		Vo2Max = 22,
		FitnessAge = 23,
		HeatAcclimationPercent = 24,
		AltitudeAcclimationPercent = 25,
		LoadAerobicLow = 26,
		LoadAerobicHigh = 27,
		LoadAnaerobic = 28,
		Acwr = 29,
		TrainingStatus = 30,
		FitnessTrend = 31,
		Steps = 32,
		StepGoal = 55,
		VigorousMinutes = 33,
		ActiveKcal = 34,
		BmrKcal = 35,
		HydrationMl = 36,
		SweatLossMl = 37,
		LoadAerobicLowTargetMin = 40,
		LoadAerobicLowTargetMax = 41,
		LoadAerobicHighTargetMin = 42,
		LoadAerobicHighTargetMax = 43,
		LoadAnaerobicTargetMin = 44,
		LoadAnaerobicTargetMax = 45,
		LoadBalanceFeedback = "CODE_6",
		AcuteLoad = 47,
		ChronicLoad = 48,
		AcuteLoadOptimalMin = 49,
		AcuteLoadOptimalMax = 50,
		AcwrStatus = "CODE_11",
		HrvBaselineLowUpperMs = 52,
		HrvBaselineBalancedLowMs = 53,
		HrvBaselineBalancedUpperMs = 54,
	};
}
