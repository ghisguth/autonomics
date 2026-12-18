using System.Globalization;
using System.Text.Json.Nodes;

using Autonomics.Analytics.Projections;

using Shouldly;

using Xunit;

namespace Autonomics.Analytics.Tests;

public sealed class DailyWellnessProjectorTests
{
	private static readonly DateOnly Day = new(2026, 3, 1);

	[Fact]
	public void ProjectShouldFillEveryColumnFromItsEndpoint()
	{
		// Arrange
		var day = new DailyRawDay(Day, FullDay());

		// Act
		var row = DailyWellnessProjector.Project(day);

		// Assert
		row.Date.ShouldBe(Day);
		row.BpSystolic.ShouldBe(121);
		row.BpDiastolic.ShouldBe(79);
		row.RestingHrBpm.ShouldBe(51);
		row.MaxHrBpm.ShouldBe(171);
		row.Spo2AvgPercent.ShouldBe(95.5m);
		row.Spo2LowestPercent.ShouldBe(88);
		row.Spo2SleepAvgPercent.ShouldBe(94.25m);
		row.RespirationWakingAvg.ShouldBe(15.5m);
		row.RespirationSleepAvg.ShouldBe(13.25m);
		row.ReadinessScore.ShouldBe(66);
		row.RecoveryTimeH.ShouldBe(20.6m);
		row.HrvLastNightMs.ShouldBe(61);
		row.Hrv7dAvgMs.ShouldBe(58);
		row.HrvStatus.ShouldBe("BALANCED");
		row.SleepScore.ShouldBe(77);
		row.SleepS.ShouldBe(26100);
		row.SleepDeepPercent.ShouldBe(21);
		row.SleepRemPercent.ShouldBe(24);
		row.SleepStressAvg.ShouldBe(12.5m);
		row.StressAvg.ShouldBe(31);
		row.BodyBatteryCharged.ShouldBe(55);
		row.BodyBatteryDrained.ShouldBe(47);
		row.Vo2Max.ShouldBe(50.8m);
		row.FitnessAge.ShouldBe(33.4m);
		row.HeatAcclimationPercent.ShouldBe(7);
		row.AltitudeAcclimationPercent.ShouldBe(9);
		row.LoadAerobicLow.ShouldBe(900.25m);
		row.LoadAerobicHigh.ShouldBe(150.5m);
		row.LoadAnaerobic.ShouldBe(26.75m);
		row.Acwr.ShouldBe(1.6m);
		row.TrainingStatus.ShouldBe(7);
		row.FitnessTrend.ShouldBe(3);
		row.TrainingDeviceId.ShouldBe(1001L);
		row.Steps.ShouldBe(9100);
		row.StepGoal.ShouldBe(10000);
		row.VigorousMinutes.ShouldBe(12);
		row.ActiveKcal.ShouldBe(640.5m);
		row.BmrKcal.ShouldBe(1700m);
		row.HydrationMl.ShouldBe(2100m);
		row.SweatLossMl.ShouldBe(450m);
		row.ProjectorVersion.ShouldBe(DailyWellnessProjector.Version);
		row.LoadAerobicLowTargetMin.ShouldBe(300.5m);
		row.LoadAerobicLowTargetMax.ShouldBe(620m);
		row.LoadAerobicHighTargetMin.ShouldBe(210m);
		row.LoadAerobicHighTargetMax.ShouldBe(480.25m);
		row.LoadAnaerobicTargetMin.ShouldBe(40m);
		row.LoadAnaerobicTargetMax.ShouldBe(130.75m);
		row.LoadBalanceFeedback.ShouldBe("ON_TARGET");
		row.AcuteLoad.ShouldBe(512m);
		row.ChronicLoad.ShouldBe(430m);
		row.AcuteLoadOptimalMin.ShouldBe(344m);
		row.AcuteLoadOptimalMax.ShouldBe(645.5m);
		row.AcwrStatus.ShouldBe("OPTIMAL");
		row.HrvBaselineLowUpperMs.ShouldBe(44);
		row.HrvBaselineBalancedLowMs.ShouldBe(47);
		row.HrvBaselineBalancedUpperMs.ShouldBe(63);
	}

	[Fact]
	public void ProjectShouldFillTheTargetRangesFromTheCommittedSamples()
	{
		// Arrange
		var status = JsonNode.Parse(File.ReadAllText(SamplePath("training_status")))!;
		var hrv = JsonNode.Parse(File.ReadAllText(SamplePath("hrv")))!;
		var loads = status["mostRecentTrainingLoadBalance"]!["metricsTrainingLoadBalanceDTOMap"]!.AsObject().Single().Value!;
		var acute = status["mostRecentTrainingStatus"]!["latestTrainingStatusData"]!.AsObject().Single().Value!["acuteTrainingLoadDTO"]!;
		var baseline = hrv["hrvSummary"]!["baseline"]!;
		var day = Raw(("training_status", status.ToJsonString()), ("hrv", hrv.ToJsonString()));

		// Act
		var row = DailyWellnessProjector.Project(day);

		// Assert
		Expect(row.LoadAerobicLowTargetMin, loads["monthlyLoadAerobicLowTargetMin"]);
		Expect(row.LoadAerobicLowTargetMax, loads["monthlyLoadAerobicLowTargetMax"]);
		Expect(row.LoadAerobicHighTargetMin, loads["monthlyLoadAerobicHighTargetMin"]);
		Expect(row.LoadAerobicHighTargetMax, loads["monthlyLoadAerobicHighTargetMax"]);
		Expect(row.LoadAnaerobicTargetMin, loads["monthlyLoadAnaerobicTargetMin"]);
		Expect(row.LoadAnaerobicTargetMax, loads["monthlyLoadAnaerobicTargetMax"]);
		row.LoadBalanceFeedback.ShouldNotBeNull().ShouldBe(loads["trainingBalanceFeedbackPhrase"]!.GetValue<string>());
		Expect(row.AcuteLoad, acute["dailyTrainingLoadAcute"]);
		Expect(row.ChronicLoad, acute["dailyTrainingLoadChronic"]);
		Expect(row.AcuteLoadOptimalMin, acute["minTrainingLoadChronic"]);
		Expect(row.AcuteLoadOptimalMax, acute["maxTrainingLoadChronic"]);
		row.AcwrStatus.ShouldNotBeNull().ShouldBe(acute["acwrStatus"]!.GetValue<string>());
		Expect(row.HrvBaselineLowUpperMs, baseline["lowUpper"]);
		Expect(row.HrvBaselineBalancedLowMs, baseline["balancedLow"]);
		Expect(row.HrvBaselineBalancedUpperMs, baseline["balancedUpper"]);
	}

	[Fact]
	public void ProjectShouldLeaveTheTargetRangesNullForAnOldDeviceAndKeepItsStatus()
	{
		// Arrange
		const string oldDevice = """{"mostRecentTrainingLoadBalance":{"metricsTrainingLoadBalanceDTOMap":null},"mostRecentTrainingStatus":{"latestTrainingStatusData":{"1001":{"calendarDate":"2026-03-01","primaryTrainingDevice":true,"trainingStatus":4,"acuteTrainingLoadDTO":null,"loadTunnelMin":10,"loadTunnelMax":20,"weeklyTrainingLoad":15}}}}""";

		// Act
		var row = DailyWellnessProjector.Project(Raw(("training_status", oldDevice)));

		// Assert
		row.TrainingStatus.ShouldBe(4);
		row.TrainingDeviceId.ShouldBe(1001L);
		AssertNoTrainingRanges(row);
	}

	[Fact]
	public void ProjectShouldReadEachRangeFieldIndependentlyAndKeepAZero()
	{
		// Arrange
		const string status = """{"mostRecentTrainingLoadBalance":{"metricsTrainingLoadBalanceDTOMap":{"1001":{"primaryTrainingDevice":true,"monthlyLoadAerobicLowTargetMin":0,"monthlyLoadAerobicLowTargetMax":"620","monthlyLoadAnaerobicTargetMin":5}}},"mostRecentTrainingStatus":{"latestTrainingStatusData":{"1001":{"primaryTrainingDevice":true,"acuteTrainingLoadDTO":{"dailyTrainingLoadAcute":0,"acwrStatus":3,"minTrainingLoadChronic":90,"maxTrainingLoadChronic":10}}}}}""";

		// Act
		var row = DailyWellnessProjector.Project(Raw(("training_status", status)));

		// Assert
		row.LoadAerobicLowTargetMin.ShouldBe(0m);
		row.LoadAerobicLowTargetMax.ShouldBeNull();
		row.LoadAerobicHighTargetMin.ShouldBeNull();
		row.LoadAnaerobicTargetMin.ShouldBe(5m);
		row.LoadBalanceFeedback.ShouldBeNull();
		row.AcuteLoad.ShouldBe(0m);
		row.ChronicLoad.ShouldBeNull();
		row.AcwrStatus.ShouldBeNull();
		row.AcuteLoadOptimalMin.ShouldBe(90m);
		row.AcuteLoadOptimalMax.ShouldBe(10m);
	}

	[Fact]
	public void ProjectShouldLeaveTheHrvBaselineNullWhenAbsentAndKeepAPartialOne()
	{
		// Arrange
		var none = Raw(("hrv", """{"hrvSummary":{"status":"BALANCED","baseline":null}}"""));
		var partial = Raw(("hrv", """{"hrvSummary":{"baseline":{"lowUpper":40,"balancedUpper":"60"}}}"""));
		var fractional = Raw(("hrv", """{"hrvSummary":{"baseline":{"lowUpper":52.5,"balancedLow":47.4,"balancedUpper":0}}}"""));

		// Act
		var absent = DailyWellnessProjector.Project(none);
		var some = DailyWellnessProjector.Project(partial);
		var rounded = DailyWellnessProjector.Project(fractional);

		// Assert
		absent.HrvStatus.ShouldBe("BALANCED");
		absent.HrvBaselineLowUpperMs.ShouldBeNull();
		absent.HrvBaselineBalancedLowMs.ShouldBeNull();
		absent.HrvBaselineBalancedUpperMs.ShouldBeNull();
		some.HrvBaselineLowUpperMs.ShouldBe(40);
		some.HrvBaselineBalancedLowMs.ShouldBeNull();
		some.HrvBaselineBalancedUpperMs.ShouldBeNull();
		rounded.HrvBaselineLowUpperMs.ShouldBe(53);
		rounded.HrvBaselineBalancedLowMs.ShouldBe(47);
		rounded.HrvBaselineBalancedUpperMs.ShouldBe(0);
	}

	[Theory]
	[InlineData(5040, "84.0")]
	[InlineData(1234, "20.6")]
	[InlineData(0, "0.0")]
	public void RecoveryTimeShouldBeMinutesTurnedIntoHoursWithOneDecimal(int minutes, string hours)
	{
		// Arrange
		var day = Raw(("training_readiness", $$"""[{"timestamp":"2026-03-01T10:00:00.0","recoveryTime":{{minutes}}}]"""));

		// Act
		var row = DailyWellnessProjector.Project(day);

		// Assert
		row.RecoveryTimeH.ShouldBe(decimal.Parse(hours, CultureInfo.InvariantCulture));
	}

	[Fact]
	public void ProjectShouldTakeTheNewestReadinessEntryWhateverTheListOrder()
	{
		// Arrange
		const string older = """{"timestamp":"2026-03-01T06:00:00.0","score":40,"recoveryTime":60}""";
		const string newer = """{"timestamp":"2026-03-01T14:00:00.0","score":71,"recoveryTime":120}""";

		// Act
		var oldestFirst = DailyWellnessProjector.Project(Raw(("training_readiness", $"[{older},{newer}]")));
		var newestFirst = DailyWellnessProjector.Project(Raw(("training_readiness", $"[{newer},{older}]")));

		// Assert
		oldestFirst.ReadinessScore.ShouldBe(71);
		oldestFirst.RecoveryTimeH.ShouldBe(2.0m);
		newestFirst.ReadinessScore.ShouldBe(71);
		newestFirst.RecoveryTimeH.ShouldBe(2.0m);
	}

	[Fact]
	public void ProjectShouldAcceptAReadinessObjectAndAnEntryWithoutATimestamp()
	{
		// Arrange / Act
		var single = DailyWellnessProjector.Project(Raw(("training_readiness", """{"score":55}""")));
		var untimed = DailyWellnessProjector.Project(Raw(("training_readiness", """[{"score":44},{"score":33}]""")));

		// Assert
		single.ReadinessScore.ShouldBe(55);
		untimed.ReadinessScore.ShouldBe(44);
	}

	[Fact]
	public void ProjectShouldAcceptAFractionlessNumberForAnIntegerColumn()
	{
		// Arrange
		var day = Raw(("rhr_day", """{"allMetrics":{"metricsMap":{"WELLNESS_RESTING_HEART_RATE":[{"value":52.0}]}}}"""), ("stats_and_body", """{"totalSteps":8000.0,"maxHeartRate":171.6}"""));

		// Act
		var row = DailyWellnessProjector.Project(day);

		// Assert
		row.RestingHrBpm.ShouldBe(52);
		row.Steps.ShouldBe(8000);
		row.MaxHrBpm.ShouldBe(172);
	}

	[Fact]
	public void ProjectShouldRoundIntegerColumnsHalfAwayFromZeroNotToEven()
	{
		// Arrange
		var day = Raw(("stats_and_body", """{"totalSteps":2.5,"maxHeartRate":171.5,"vigorousIntensityMinutes":3.5}"""));

		// Act
		var row = DailyWellnessProjector.Project(day);

		// Assert
		row.Steps.ShouldBe(3);
		row.MaxHrBpm.ShouldBe(172);
		row.VigorousMinutes.ShouldBe(4);
	}

	[Fact]
	public void ProjectShouldTakeTheFirstElementOfAList()
	{
		// Arrange
		var day = Raw(("body_battery", """[{"charged":55,"drained":47},{"charged":1,"drained":2}]"""), ("blood_pressure", """{"measurementSummaries":[{"systolic":120,"diastolic":80},{"systolic":1,"diastolic":2}]}"""));

		// Act
		var row = DailyWellnessProjector.Project(day);

		// Assert
		row.BodyBatteryCharged.ShouldBe(55);
		row.BodyBatteryDrained.ShouldBe(47);
		row.BpSystolic.ShouldBe(120);
		row.BpDiastolic.ShouldBe(80);
	}

	[Fact]
	public void ProjectShouldKeepAZeroAndLeaveAMissingValueNull()
	{
		// Arrange
		var day = Raw(("stats_and_body", """{"totalSteps":0,"vigorousIntensityMinutes":0}"""), ("max_metrics", """[{"heatAltitudeAcclimation":{"heatAcclimationPercentage":0,"acclimationPercentage":0}}]"""));

		// Act
		var row = DailyWellnessProjector.Project(day);

		// Assert
		row.Steps.ShouldBe(0);
		row.VigorousMinutes.ShouldBe(0);
		row.HeatAcclimationPercent.ShouldBe(0);
		row.AltitudeAcclimationPercent.ShouldBe(0);
		row.MaxHrBpm.ShouldBeNull();
		row.HydrationMl.ShouldBeNull();
		row.ReadinessScore.ShouldBeNull();
		row.TrainingDeviceId.ShouldBeNull();
	}

	[Fact]
	public void ProjectShouldReadTheStepGoalFromTheCommittedSample()
	{
		// Arrange
		var stats = JsonNode.Parse(File.ReadAllText(RepoSamplePath("stats_and_body")))!;
		var day = Raw(("stats_and_body", stats.ToJsonString()));

		// Act
		var row = DailyWellnessProjector.Project(day);

		// Assert
		row.Steps.ShouldBe(stats["totalSteps"]!.GetValue<int>());
		row.StepGoal.ShouldBe(stats["dailyStepGoal"]!.GetValue<int>());
		row.StepGoal.ShouldBe(16440);
	}

	[Theory]
	[InlineData("""{}""")]
	[InlineData("""{"dailyStepGoal":"16440"}""")]
	[InlineData("""{"dailyStepGoal":null}""")]
	[InlineData("""{"dailyStepGoal":true}""")]
	[InlineData("""{"dailyStepGoal":{"value":16440}}""")]
	public void ProjectShouldGiveANullStepGoalWhenTheGoalIsAbsentOrNotANumber(string payload)
	{
		// Arrange
		var day = Raw(("stats_and_body", payload));

		// Act
		var row = DailyWellnessProjector.Project(day);

		// Assert
		row.StepGoal.ShouldBeNull();
	}

	[Theory]
	[InlineData("""{"totalSteps":"8000","maxHeartRate":true}""")]
	[InlineData("""{"totalSteps":null,"maxHeartRate":[]}""")]
	[InlineData("""{"totalSteps":{"value":1},"maxHeartRate":1e400}""")]
	[InlineData("""[1,2]""")]
	[InlineData("""42""")]
	[InlineData("""null""")]
	public void ProjectShouldTurnAWrongJsonKindIntoNull(string payload)
	{
		// Arrange
		var day = Raw(("stats_and_body", payload));

		// Act
		var row = DailyWellnessProjector.Project(day);

		// Assert
		row.Steps.ShouldBeNull();
		row.MaxHrBpm.ShouldBeNull();
		row.SourceEndpoints.ShouldBe(["stats_and_body"]);
	}

	[Fact]
	public void ProjectShouldTurnAWrongKindOfTextColumnAndANumberOutOfRangeIntoNull()
	{
		// Arrange
		var day = Raw(("hrv", """{"hrvSummary":{"status":7,"lastNightAvg":9999999999}}"""));

		// Act
		var row = DailyWellnessProjector.Project(day);

		// Assert
		row.HrvStatus.ShouldBeNull();
		row.HrvLastNightMs.ShouldBeNull();
	}

	[Fact]
	public void ProjectShouldReadMaxMetricsAsAListAndAsAnObject()
	{
		// Arrange
		const string body = """{"generic":{"vo2MaxPreciseValue":48.26},"heatAltitudeAcclimation":{"heatAcclimationPercentage":5,"acclimationPercentage":6}}""";

		// Act
		var list = DailyWellnessProjector.Project(Raw(("max_metrics", $"[{body}]")));
		var obj = DailyWellnessProjector.Project(Raw(("max_metrics", body)));

		// Assert
		foreach (var row in new[] { list, obj })
		{
			row.Vo2Max.ShouldBe(48.3m);
			row.HeatAcclimationPercent.ShouldBe(5);
			row.AltitudeAcclimationPercent.ShouldBe(6);
		}
	}

	[Theory]
	[InlineData("50.25", "50.3")]
	[InlineData("50.24", "50.2")]
	public void ProjectShouldRoundVo2MaxAndFitnessAgeToOneDecimalAwayFromZero(string number, string expected)
	{
		// Arrange
		var day = Raw(("max_metrics", """[{"generic":{"vo2MaxPreciseValue":RAW}}]""".Replace("RAW", number, StringComparison.Ordinal)), ("fitnessage", """{"fitnessAge":RAW}""".Replace("RAW", number, StringComparison.Ordinal)));

		// Act
		var row = DailyWellnessProjector.Project(day);

		// Assert
		row.Vo2Max.ShouldBe(decimal.Parse(expected, CultureInfo.InvariantCulture));
		row.FitnessAge.ShouldBe(decimal.Parse(expected, CultureInfo.InvariantCulture));
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void ProjectShouldPickThePrimaryTrainingDeviceWhateverTheKeyOrder(bool reversed)
	{
		// Arrange
		var day = Raw(("training_status", TrainingStatus(reversed)));

		// Act
		var row = DailyWellnessProjector.Project(day);

		// Assert
		row.TrainingDeviceId.ShouldBe(2002L);
		row.LoadAerobicLow.ShouldBe(222m);
		row.Acwr.ShouldBe(1.2m);
		row.TrainingStatus.ShouldBe(4);
		row.FitnessTrend.ShouldBe(2);
		row.LoadAerobicLowTargetMin.ShouldBe(222.5m);
		row.LoadAerobicLowTargetMax.ShouldBe(333m);
		row.LoadAerobicHighTargetMin.ShouldBe(44m);
		row.LoadAerobicHighTargetMax.ShouldBe(55m);
		row.LoadAnaerobicTargetMin.ShouldBe(6m);
		row.LoadAnaerobicTargetMax.ShouldBe(7m);
		row.LoadBalanceFeedback.ShouldBe("FLAGGED_PHRASE");
		row.AcuteLoad.ShouldBe(222m);
		row.ChronicLoad.ShouldBe(200m);
		row.AcuteLoadOptimalMin.ShouldBe(160m);
		row.AcuteLoadOptimalMax.ShouldBe(300m);
		row.AcwrStatus.ShouldBe("OPTIMAL");
	}

	[Fact]
	public void ProjectShouldFallBackToTheLatestCalendarDateThenTheSmallestDeviceId()
	{
		// Arrange
		var latest = Raw(("training_status", StatusDay(("5", "2026-02-27", false, 1), ("9", "2026-03-01", false, 2))));
		var sameDate = Raw(("training_status", StatusDay(("30", "2026-03-01", false, 1), ("20", "2026-03-01", false, 2))));
		var undated = Raw(("training_status", StatusDay(("30", null, false, 1), ("20", null, false, 2))));

		// Act / Assert
		DailyWellnessProjector.Project(latest).TrainingDeviceId.ShouldBe(9L);
		DailyWellnessProjector.Project(latest).TrainingStatus.ShouldBe(2);
		DailyWellnessProjector.Project(sameDate).TrainingDeviceId.ShouldBe(20L);
		DailyWellnessProjector.Project(undated).TrainingDeviceId.ShouldBe(20L);
	}

	[Fact]
	public void ProjectShouldNullAValueTheNumeric41ColumnsCannotHold()
	{
		// Arrange
		var day = Raw(
			("training_readiness", """[{"timestamp":"2026-03-01T10:00:00.0","recoveryTime":60000}]"""),
			("max_metrics", """[{"generic":{"vo2MaxPreciseValue":1000}}]"""),
			("fitnessage", """{"fitnessAge":-1000.5}"""));

		// Act
		var row = DailyWellnessProjector.Project(day);

		// Assert
		row.RecoveryTimeH.ShouldBeNull();
		row.Vo2Max.ShouldBeNull();
		row.FitnessAge.ShouldBeNull();
		DailyWellnessProjector.Project(Raw(("max_metrics", """[{"generic":{"vo2MaxPreciseValue":999.94}}]"""))).Vo2Max.ShouldBe(999.9m);
	}

	[Fact]
	public void ProjectShouldCombineTheFlagAndDateOfBothMapsPerDevice()
	{
		// Arrange: 10 is flagged only in the load map, 20 is dated later only in the status map.
		var day = Raw(("training_status", """{"mostRecentTrainingLoadBalance":{"metricsTrainingLoadBalanceDTOMap":{"10":{"primaryTrainingDevice":true,"calendarDate":"2026-02-01"},"20":{"calendarDate":"2026-02-01"}}},"mostRecentTrainingStatus":{"latestTrainingStatusData":{"10":{"calendarDate":"2026-02-01"},"20":{"calendarDate":"2026-03-01"}}}}"""));
		var dates = Raw(("training_status", """{"mostRecentTrainingLoadBalance":{"metricsTrainingLoadBalanceDTOMap":{"10":{"calendarDate":"2026-03-01"},"20":{"calendarDate":"2026-02-01"}}},"mostRecentTrainingStatus":{"latestTrainingStatusData":{"10":{"calendarDate":"2026-01-01"},"20":{"calendarDate":"2026-01-01"}}}}"""));

		// Act / Assert
		DailyWellnessProjector.Project(day).TrainingDeviceId.ShouldBe(10L);
		DailyWellnessProjector.Project(dates).TrainingDeviceId.ShouldBe(10L);
	}

	[Fact]
	public void ProjectShouldReadTheDeviceFromWhicheverMapHoldsIt()
	{
		// Arrange
		var day = Raw(("training_status", """{"mostRecentTrainingLoadBalance":{"metricsTrainingLoadBalanceDTOMap":{"7":{"calendarDate":"2026-03-01","monthlyLoadAnaerobic":12.5}}}}"""));

		// Act
		var row = DailyWellnessProjector.Project(day);

		// Assert
		row.TrainingDeviceId.ShouldBe(7L);
		row.LoadAnaerobic.ShouldBe(12.5m);
		row.TrainingStatus.ShouldBeNull();
	}

	[Theory]
	[InlineData("-1", null)]
	[InlineData("-2", null)]
	[InlineData("-0.5", null)]
	[InlineData("0", 0)]
	[InlineData("31", 31)]
	public void ProjectShouldTurnGarminNegativeStressSentinelsIntoNull(string value, int? expected)
	{
		// Arrange
		var day = Raw(("stress", $$"""{"avgStressLevel":{{value}}}"""), ("sleep", $$$"""{"dailySleepDTO":{"avgSleepStress":{{{value}}}}}"""));

		// Act
		var row = DailyWellnessProjector.Project(day);

		// Assert
		row.StressAvg.ShouldBe(expected);
		row.SleepStressAvg.ShouldBe(expected is null ? null : (decimal)expected);
	}

	[Fact]
	public void ProjectShouldNameItsSourceEndpointsSortedAndIgnoreOtherEndpoints()
	{
		// Arrange
		var day = Raw(("stress", """{"avgStressLevel":30}"""), ("hrv", "{}"), ("floors", """{"floorsAscended":4}"""), ("body_battery", "[]"));

		// Act
		var row = DailyWellnessProjector.Project(day);

		// Assert
		row.SourceEndpoints.ShouldBe(["body_battery", "hrv", "stress"]);
		DailyWellnessProjector.Endpoints.ShouldBeUnique();
		row.StressAvg.ShouldBe(30);
	}

	[Fact]
	public void ProjectShouldGiveAnAllNullRowWithItsVersionForADayWithoutReadEndpoints()
	{
		// Arrange
		var day = Raw();

		// Act
		var row = DailyWellnessProjector.Project(day);

		// Assert
		row.SourceEndpoints.ShouldBeEmpty();
		row.ProjectorVersion.ShouldBe(4);
		DailyWellnessProjector.Version.ShouldBe(4);
		DailyWellnessProjector.Endpoints.Count.ShouldBe(14);
	}

	[Fact]
	public void ProjectShouldGiveTheSameRowForTheSamePayloads()
	{
		// Arrange / Act
		var first = DailyWellnessProjector.Project(new DailyRawDay(Day, FullDay()));
		var second = DailyWellnessProjector.Project(new DailyRawDay(Day, FullDay()));

		// Assert
		second.ShouldBeEquivalentTo(first);
	}

	private static string SamplePath(string endpoint) => Path.Combine(AppContext.BaseDirectory, "Samples", "metrics", endpoint, "2026-12-06.json");

	// The committed Garmin sample the goal rule is written against; read from the repo, not copied into the output.
	private static string RepoSamplePath(string endpoint)
	{
		var dir = new DirectoryInfo(AppContext.BaseDirectory);
		while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Autonomics.slnx")))
		{
			dir = dir.Parent;
		}

		return dir is null ? throw new InvalidOperationException("Could not locate repository root containing Autonomics.slnx.") : Path.Combine(dir.FullName, "resources", "samples", "garmin", "metrics", endpoint, "2026-12-06.json");
	}

	private static void Expect(decimal? actual, JsonNode? expected)
	{
		expected.ShouldNotBeNull();
		actual.ShouldNotBeNull().ShouldBe(expected.GetValue<decimal>());
	}

	private static void Expect(int? actual, JsonNode? expected)
	{
		expected.ShouldNotBeNull();
		actual.ShouldNotBeNull().ShouldBe(expected.GetValue<int>());
	}

	private static void AssertNoTrainingRanges(DailyWellnessRow row)
	{
		row.LoadAerobicLowTargetMin.ShouldBeNull();
		row.LoadAerobicLowTargetMax.ShouldBeNull();
		row.LoadAerobicHighTargetMin.ShouldBeNull();
		row.LoadAerobicHighTargetMax.ShouldBeNull();
		row.LoadAnaerobicTargetMin.ShouldBeNull();
		row.LoadAnaerobicTargetMax.ShouldBeNull();
		row.LoadBalanceFeedback.ShouldBeNull();
		row.AcuteLoad.ShouldBeNull();
		row.ChronicLoad.ShouldBeNull();
		row.AcuteLoadOptimalMin.ShouldBeNull();
		row.AcuteLoadOptimalMax.ShouldBeNull();
		row.AcwrStatus.ShouldBeNull();
	}

	private static DailyRawDay Raw(params (string Endpoint, string Payload)[] payloads) =>
		new(Day, payloads.ToDictionary(p => p.Endpoint, p => p.Payload, StringComparer.Ordinal));

	private static string StatusDay(params (string Id, string? CalendarDate, bool Flagged, int Status)[] entries)
	{
		var items = entries.Select(e =>
			$"\"{e.Id}\":" + "{" + (e.CalendarDate is null ? string.Empty : $"\"calendarDate\":\"{e.CalendarDate}\",")
			+ $"\"primaryTrainingDevice\":{(e.Flagged ? "true" : "false")},\"trainingStatus\":{e.Status}" + "}");
		return """{"mostRecentTrainingStatus":{"latestTrainingStatusData":{""" + string.Join(",", items) + "}}}";
	}

	private static string TrainingStatus(bool reversed)
	{
		string[] status =
		[
			"""
			"2002":{"calendarDate":"2026-02-28","primaryTrainingDevice":true,"trainingStatus":4,"fitnessTrend":2,"acuteTrainingLoadDTO":{"dailyAcuteChronicWorkloadRatio":1.2,"dailyTrainingLoadAcute":222,"dailyTrainingLoadChronic":200,"minTrainingLoadChronic":160,"maxTrainingLoadChronic":300,"acwrStatus":"OPTIMAL"}}
			""",
			"""
			"1001":{"calendarDate":"2026-03-01","primaryTrainingDevice":false,"trainingStatus":9,"fitnessTrend":1,"acuteTrainingLoadDTO":{"dailyAcuteChronicWorkloadRatio":0.5,"dailyTrainingLoadAcute":111,"dailyTrainingLoadChronic":100,"minTrainingLoadChronic":80,"maxTrainingLoadChronic":150,"acwrStatus":"HIGH"}}
			""",
		];
		string[] load =
		[
			"""
			"2002":{"calendarDate":"2026-02-28","primaryTrainingDevice":true,"monthlyLoadAerobicLow":222,"monthlyLoadAerobicLowTargetMin":222.5,"monthlyLoadAerobicLowTargetMax":333,"monthlyLoadAerobicHighTargetMin":44,"monthlyLoadAerobicHighTargetMax":55,"monthlyLoadAnaerobicTargetMin":6,"monthlyLoadAnaerobicTargetMax":7,"trainingBalanceFeedbackPhrase":"FLAGGED_PHRASE"}
			""",
			"""
			"1001":{"calendarDate":"2026-03-01","primaryTrainingDevice":false,"monthlyLoadAerobicLow":111,"monthlyLoadAerobicLowTargetMin":11.5,"monthlyLoadAerobicLowTargetMax":13,"monthlyLoadAerobicHighTargetMin":14,"monthlyLoadAerobicHighTargetMax":15,"monthlyLoadAnaerobicTargetMin":16,"monthlyLoadAnaerobicTargetMax":17,"trainingBalanceFeedbackPhrase":"OTHER_PHRASE"}
			""",
		];
		if (reversed)
		{
			Array.Reverse(status);
			Array.Reverse(load);
		}

		return """{"mostRecentTrainingLoadBalance":{"metricsTrainingLoadBalanceDTOMap":{""" + string.Join(",", load)
			+ """}},"mostRecentTrainingStatus":{"latestTrainingStatusData":{""" + string.Join(",", status) + "}}}";
	}

	private static Dictionary<string, string> FullDay() => new(StringComparer.Ordinal)
	{
		["blood_pressure"] = """{"measurementSummaries":[{"systolic":121,"diastolic":79}]}""",
		["rhr_day"] = """{"allMetrics":{"metricsMap":{"WELLNESS_RESTING_HEART_RATE":[{"value":51.0}]}}}""",
		["stats_and_body"] = """{"maxHeartRate":171,"totalSteps":9100,"dailyStepGoal":10000,"vigorousIntensityMinutes":12,"activeKilocalories":640.5,"bmrKilocalories":1700.0}""",
		["spo2"] = """{"averageSpO2":95.5,"lowestSpO2":88,"avgSleepSpO2":94.25}""",
		["respiration"] = """{"avgWakingRespirationValue":15.5,"avgSleepRespirationValue":13.25}""",
		["training_readiness"] = """[{"timestamp":"2026-03-01T14:00:00.0","score":66,"recoveryTime":1234},{"timestamp":"2026-03-01T06:00:00.0","score":10,"recoveryTime":99}]""",
		["hrv"] = """{"hrvSummary":{"lastNightAvg":61,"weeklyAvg":58,"status":"BALANCED","baseline":{"lowUpper":44,"balancedLow":47,"balancedUpper":63,"markerValue":0.5}}}""",
		["sleep"] = """{"dailySleepDTO":{"sleepTimeSeconds":26100,"avgSleepStress":12.5,"sleepScores":{"overall":{"value":77},"deepPercentage":{"value":21},"remPercentage":{"value":24}}}}""",
		["stress"] = """{"avgStressLevel":31}""",
		["body_battery"] = """[{"charged":55,"drained":47}]""",
		["max_metrics"] = """[{"generic":{"vo2MaxPreciseValue":50.8},"heatAltitudeAcclimation":{"heatAcclimationPercentage":7,"acclimationPercentage":9}}]""",
		["fitnessage"] = """{"fitnessAge":33.4}""",
		["hydration"] = """{"valueInML":2100,"sweatLossInML":450}""",
		["training_status"] = """
			{"mostRecentTrainingLoadBalance":{"metricsTrainingLoadBalanceDTOMap":{"1001":{"calendarDate":"2026-03-01","primaryTrainingDevice":true,"monthlyLoadAerobicLow":900.25,"monthlyLoadAerobicHigh":150.5,"monthlyLoadAnaerobic":26.75,"monthlyLoadAerobicLowTargetMin":300.5,"monthlyLoadAerobicLowTargetMax":620,"monthlyLoadAerobicHighTargetMin":210,"monthlyLoadAerobicHighTargetMax":480.25,"monthlyLoadAnaerobicTargetMin":40,"monthlyLoadAnaerobicTargetMax":130.75,"trainingBalanceFeedbackPhrase":"ON_TARGET"}}},
			 "mostRecentTrainingStatus":{"latestTrainingStatusData":{"1001":{"calendarDate":"2026-03-01","primaryTrainingDevice":true,"trainingStatus":7,"fitnessTrend":3,"acuteTrainingLoadDTO":{"dailyAcuteChronicWorkloadRatio":1.6,"dailyTrainingLoadAcute":512,"dailyTrainingLoadChronic":430,"minTrainingLoadChronic":344,"maxTrainingLoadChronic":645.5,"acwrStatus":"OPTIMAL"}}}}}
			""",
	};
}
