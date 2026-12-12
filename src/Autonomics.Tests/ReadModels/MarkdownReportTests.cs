using Autonomics.Models;
using Autonomics.ReadModels;

using Shouldly;

using Xunit;

namespace Autonomics.Tests.ReadModels;

public sealed class MarkdownReportTests
{
	private static readonly LocalCalendar Calendar = new("America/Los_Angeles");
	private static readonly DateOnly From = new(2026, 12, 7);
	private static readonly DateOnly To = new(2026, 12, 9);

	[Fact]
	public void RenderShouldPrintADashForNullAndKeepZeroAsZero()
	{
		// Arrange
		var data = Data() with { Days = [new DailyWellnessDto { Date = From, BodyBatteryCharged = 0, BodyBatteryDrained = null, Steps = 0, HydrationMl = null }] };

		// Act
		var text = MarkdownReport.Render(data, "<version>", Calendar);

		// Assert
		text.ShouldContain("| 2026-12-07 | 0 | — | 0 | — | — | — | — | — |");
	}

	[Fact]
	public void RenderShouldEscapePipesAndFlattenLineBreaksInTextCells()
	{
		// Arrange
		var data = Data() with
		{
			Days = [new DailyWellnessDto { Date = From, HrvStatus = "BAL|ANCED\r\nok" }],
		};

		// Act
		var text = MarkdownReport.Render(data, "<version>", Calendar);

		// Assert
		text.ShouldContain("BAL\\|ANCED ok");
	}

	[Fact]
	public void RenderShouldPrintBodyWeightOutliersAndMissingCellsInTheStrengthMatrix()
	{
		// Arrange
		var strength = new StrengthResponse
		{
			From = From,
			To = To,
			Sessions = 2,
			SpanDays = 3,
			Routines =
			[
				new StrengthRoutineDto
				{
					Routine = "Full | Body",
					Sessions = [new StrengthSessionDto { ActivityId = 1, Date = From }, new StrengthSessionDto { ActivityId = 2, Date = To }],
					Exercises =
					[
						new StrengthExerciseDto
						{
							Exercise = "Pull Up",
							Cells = [new StrengthCellDto { ActivityId = 1, Performed = true, Outlier = false }, new StrengthCellDto { ActivityId = 2, Performed = false, Outlier = false }],
						},
						new StrengthExerciseDto
						{
							Exercise = "Squat",
							Cells = [new StrengthCellDto { ActivityId = 1, Performed = true, MaxWeightKg = 0m, Outlier = false }, new StrengthCellDto { ActivityId = 2, Performed = true, MaxWeightKg = 82.5m, Outlier = true }],
							DeltaKg = 82.5m,
						},
					],
				},
			],
		};

		// Act
		var text = MarkdownReport.Render(Data() with { Strength = strength }, "<version>", Calendar);

		// Assert
		text.ShouldContain("| Pull Up | BW | — | — | — | — |");
		text.ShouldContain("| Squat | 0 | 82.5* | — | — | 82.5 |");
		text.ShouldContain("| Exercise | 2026-12-07 | 2026-12-09 | First third | Last third | Δ kg |");
	}

	[Fact]
	public void RenderShouldPrintSetsAndWorkMinutesPerWeekAndRepsPerSetInTheStrengthMatrix()
	{
		// Arrange
		var strength = new StrengthResponse
		{
			From = From,
			To = To,
			Sessions = 1,
			SpanDays = 1,
			SetsPerWeek = 12.5m,
			WorkMinutesPerWeek = 90m,
			Routines =
			[
				new StrengthRoutineDto
				{
					Routine = "A",
					Sessions = [new StrengthSessionDto { ActivityId = 1, Date = From }],
					Exercises =
					[
						new StrengthExerciseDto { Exercise = "Squat", Cells = [new StrengthCellDto { ActivityId = 1, Performed = true, MaxWeightKg = 60m, Sets = 3, Reps = 25, Outlier = true }] },
						new StrengthExerciseDto { Exercise = "Pull Up", Cells = [new StrengthCellDto { ActivityId = 1, Performed = true, Sets = 2, Reps = 10, Outlier = false }] },
						new StrengthExerciseDto { Exercise = "Row", Cells = [new StrengthCellDto { ActivityId = 1, Performed = true, MaxWeightKg = 30m, Outlier = false }] },
					],
				},
			],
		};

		// Act
		var text = MarkdownReport.Render(Data() with { Strength = strength }, "<version>", Calendar);

		// Assert
		text.ShouldContain("12.5 sets per week, 90 work min per week");
		text.ShouldContain("| Squat | 60 ×8* |");
		text.ShouldContain("| Pull Up | BW ×5 |");
		text.ShouldContain("| Row | 30 |");
	}

	[Fact]
	public void RenderShouldTellStrengthColumnsApartAcrossYearsAndForSessionsOnTheSameDay()
	{
		// Arrange
		var strength = new StrengthResponse
		{
			From = new DateOnly(2025, 12, 7),
			To = To,
			Sessions = 4,
			SpanDays = 368,
			Routines =
			[
				new StrengthRoutineDto
				{
					Routine = "A",
					Sessions =
					[
						new StrengthSessionDto { ActivityId = 1, Date = new DateOnly(2025, 12, 7) },
						new StrengthSessionDto { ActivityId = 2, Date = From },
						new StrengthSessionDto { ActivityId = 3, Date = From },
						new StrengthSessionDto { ActivityId = 4, Date = From },
					],
					Exercises = [new StrengthExerciseDto { Exercise = "Squat", Cells = [.. Enumerable.Range(1, 4).Select(i => new StrengthCellDto { ActivityId = i, Performed = true, MaxWeightKg = 20m, Outlier = false })] }],
				},
			],
		};

		// Act
		var text = MarkdownReport.Render(Data() with { Strength = strength }, "<version>", Calendar);

		// Assert
		text.ShouldContain("| Exercise | 2025-12-07 | 2026-12-07 | 2026-12-07 #2 | 2026-12-07 #3 | First third | Last third | Δ kg |");
	}

	[Theory]
	[InlineData(329.4, "5:29")]
	[InlineData(329.5, "5:30")]
	[InlineData(359.6, "6:00")]
	public void RenderShouldRoundPaceToWholeSecondsBeforeFormattingMinutesAndSeconds(double seconds, string expected)
	{
		// Arrange
		var group = new RunWorkoutGroupDto
		{
			WorkoutType = WorkoutType.Threshold,
			Basis = RunComparisonBasis.Peak,
			Verdict = RunComparisonVerdict.InsufficientData,
			Sessions = [new RunComparisonSessionDto { ActivityId = 1, Date = From, HrSource = "wrist", AvgPaceSPerKm = (decimal)seconds }],
		};
		var runs = new RunComparisonsResponse { From = From, To = To, TotalRuns = 1, Groups = [group] };

		// Act
		var text = MarkdownReport.Render(Data() with { Runs = runs }, "<version>", Calendar);

		// Assert
		text.ShouldContain($"| 2026-12-07 | — | {expected} |");
		text.ShouldContain("**Verdict:** insufficientData");
	}

	[Theory]
	[InlineData(3599.6, "1:00")]
	[InlineData(3599.4, "0:59")]
	[InlineData(27000, "7:30")]
	public void RenderShouldRoundDurationsToWholeSecondsBeforeFormattingHoursAndMinutes(double seconds, string expected)
	{
		// Arrange
		var strength = new StrengthResponse
		{
			From = From,
			To = To,
			Sessions = 1,
			SpanDays = 3,
			Routines = [new StrengthRoutineDto { Routine = "A", Sessions = [new StrengthSessionDto { ActivityId = 1, Date = From, DurationS = (decimal)seconds }], Exercises = [] }],
		};

		// Act
		var text = MarkdownReport.Render(Data() with { Strength = strength }, "<version>", Calendar);

		// Assert
		text.ShouldContain($"| 2026-12-07 | {expected} |");
	}

	[Fact]
	public void RenderShouldNameKnownCodesAndKeepAnUnknownCode()
	{
		// Arrange
		var data = Data() with { Days = [new DailyWellnessDto { Date = From, TrainingStatus = 7, FitnessTrend = 42 }] };

		// Act
		var text = MarkdownReport.Render(data, "<version>", Calendar);

		// Assert
		text.ShouldContain("| Code 42 | Tapering |");
	}

	[Fact]
	public void RenderShouldPrintEveryHeadingInOrderAndEndWithOneLineFeed()
	{
		// Act
		var text = MarkdownReport.Render(Data(), "<version>", Calendar);

		// Assert
		text.ShouldStartWith("# Health & Fitness Progress Report\n");
		text.ShouldNotContain("\r");
		text.ShouldEndWith("\n");
		text.ShouldNotEndWith("\n\n");
		text.Split('\n').Where(l => l.StartsWith("## ", StringComparison.Ordinal)).ShouldBe(
		[
			"## Readiness Throttle",
			"## Executive Summary",
			"## Weekly Summary",
			"## VO2 Max & Training Status",
			"## Training Load (Monthly Cumulative)",
			"## HRV & Recovery",
			"## Sleep — Daily Detail",
			"## Cardiovascular & Vital Signs",
			"## Energy, Activity & Hydration",
			"## Body Composition",
			"## Run Workout Comparison (like-for-like)",
			"## Strength Training — Progression by Routine",
		]);
		text.ShouldContain("**Version:** <version>");
		text.ShouldContain("**Generated:** 2026-12-10 14:03 -08:00 (America/Los_Angeles)");
		text.ShouldContain("_No data in range._");
	}

	private static ExportData Data()
	{
		var signal = new ThrottleSignalDto { Verdict = ThrottleVerdict.NoData, BaselineCount = 0 };
		var shortSleep = new ThrottleShortSleepDto { Verdict = ThrottleVerdict.NoData, NightsInWindow = 0 };
		var day = new ThrottleDayDto { Date = To, Condition = ThrottleCondition.Unknown, Hrv = signal, Sleep = signal, Readiness = signal, ShortSleep = shortSleep };
		return new ExportData(
			From,
			To,
			new DateTimeOffset(2026, 12, 10, 22, 3, 0, TimeSpan.Zero),
			day,
			[day],
			new SummaryResponse { From = From, To = To, Days = 3, DaysWithData = 0, Vo2Max = new Vo2RangeDto(), RunSessions = 0, RunDistanceKm = 0m, RunTimeS = 0m, StrengthSessions = 0, SwimSessions = 0, TotalLoad = 0m },
			new WeeklyResponse { From = From, To = To, Weeks = [] },
			[],
			[],
			new RunComparisonsResponse { From = From, To = To, TotalRuns = 0, Groups = [] },
			new StrengthResponse { From = From, To = To, Sessions = 0, SpanDays = 3, Routines = [] });
	}
}
