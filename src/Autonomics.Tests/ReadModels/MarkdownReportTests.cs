using Autonomics.Analytics.Rollups;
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
			PlannedSessionsPerWeek = 0,
			PlannedSessions = 0m,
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
			PlannedSessionsPerWeek = 0,
			PlannedSessions = 0m,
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
			PlannedSessionsPerWeek = 0,
			PlannedSessions = 0m,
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
			Sessions = [new RunComparisonSessionDto { ActivityId = 1, Date = From, HrSource = "wrist", HrSourceFlagged = false, AvgPaceSPerKm = (decimal)seconds }],
		};
		var runs = new RunComparisonsResponse { From = From, To = To, TotalRuns = 1, Groups = [group] };

		// Act
		var text = MarkdownReport.Render(Data() with { Runs = runs }, "<version>", Calendar);

		// Assert
		text.ShouldContain($"| 2026-12-07 | — | {expected} |");
		text.ShouldContain("**Verdict:** insufficientData");
	}

	[Fact]
	public void RenderShouldMarkAFlaggedHardRunInTheHrSourceColumn()
	{
		// Arrange
		var group = new RunWorkoutGroupDto
		{
			WorkoutType = WorkoutType.Intervals,
			Basis = RunComparisonBasis.Peak,
			Verdict = RunComparisonVerdict.InsufficientData,
			Sessions =
			[
				new RunComparisonSessionDto { ActivityId = 1, Date = From, HrSource = "optical", HrSourceFlagged = true },
				new RunComparisonSessionDto { ActivityId = 2, Date = To, HrSource = "strap", HrSourceFlagged = false },
			],
		};
		var runs = new RunComparisonsResponse { From = From, To = To, TotalRuns = 2, Groups = [group] };

		// Act
		var text = MarkdownReport.Render(Data() with { Runs = runs }, "<version>", Calendar);

		// Assert
		text.ShouldContain("optical (no strap)");
		text.ShouldNotContain("strap (no strap)");
	}

	[Fact]
	public void RenderShouldMarkAnUnflaggedUnknownHrSourceWithoutTheNoStrapSuffix()
	{
		// passes-at-base: an unflagged source renders as-is; M4.69 keeps it so an unknown source never reads as optical.
		// Arrange
		var group = new RunWorkoutGroupDto
		{
			WorkoutType = WorkoutType.Intervals,
			Basis = RunComparisonBasis.Peak,
			Verdict = RunComparisonVerdict.InsufficientData,
			Sessions = [new RunComparisonSessionDto { ActivityId = 1, Date = From, HrSource = "unknown", HrSourceFlagged = false }],
		};
		var runs = new RunComparisonsResponse { From = From, To = To, TotalRuns = 1, Groups = [group] };

		// Act
		var text = MarkdownReport.Render(Data() with { Runs = runs }, "<version>", Calendar);

		// Assert
		text.ShouldContain("| unknown |");
		text.ShouldNotContain("(no strap)");
	}

	[Fact]
	public void RenderShouldNameARoutedLongZ2GroupInItsHeading()
	{
		// Arrange
		var group = new RunWorkoutGroupDto
		{
			WorkoutType = WorkoutType.LongZ2,
			Route = "River bend",
			Basis = RunComparisonBasis.SteadyState,
			Verdict = RunComparisonVerdict.InsufficientData,
			Sessions = [new RunComparisonSessionDto { ActivityId = 1, Date = From, HrSource = "strap", HrSourceFlagged = false }],
		};
		var runs = new RunComparisonsResponse { From = From, To = To, TotalRuns = 1, Groups = [group] };

		// Act
		var text = MarkdownReport.Render(Data() with { Runs = runs }, "<version>", Calendar);

		// Assert
		text.ShouldContain("### longZ2 — River bend (1 sessions)");
	}

	[Fact]
	public void RenderShouldShowAPlannedZ2FlagColumnOnlyWhenAPlannedZ2RunWasFlagged()
	{
		// Arrange
		var flagged = new RunWorkoutGroupDto
		{
			WorkoutType = WorkoutType.LongZ2,
			Basis = RunComparisonBasis.SteadyState,
			Verdict = RunComparisonVerdict.InsufficientData,
			Sessions =
			[
				new RunComparisonSessionDto { ActivityId = 1, Date = From, HrSource = "strap", HrSourceFlagged = false, Z2ComplianceFlag = "planned Z2, avg HR 138 bpm (limit 130)" },
				new RunComparisonSessionDto { ActivityId = 2, Date = To, HrSource = "strap", HrSourceFlagged = false },
			],
		};
		var plain = new RunWorkoutGroupDto
		{
			WorkoutType = WorkoutType.Threshold,
			Basis = RunComparisonBasis.Peak,
			Verdict = RunComparisonVerdict.InsufficientData,
			Sessions = [new RunComparisonSessionDto { ActivityId = 3, Date = From, HrSource = "strap", HrSourceFlagged = false }],
		};
		var runs = new RunComparisonsResponse { From = From, To = To, TotalRuns = 3, Groups = [flagged, plain] };

		// Act
		var text = MarkdownReport.Render(Data() with { Runs = runs }, "<version>", Calendar);

		// Assert
		text.ShouldContain("Z2 flag");
		text.ShouldContain("| planned Z2, avg HR 138 bpm (limit 130) |");
	}

	[Fact]
	public void RenderShouldShowAnExcludedCadenceLockColumnOnlyWhenAMinuteWasExcluded()
	{
		// Arrange
		var withLock = new RunWorkoutGroupDto
		{
			WorkoutType = WorkoutType.LongZ2,
			Basis = RunComparisonBasis.SteadyState,
			Verdict = RunComparisonVerdict.InsufficientData,
			Sessions =
			[
				new RunComparisonSessionDto { ActivityId = 1, Date = From, HrSource = "strap", HrSourceFlagged = false, CadenceLockExcludedMin = 2.5m },
				new RunComparisonSessionDto { ActivityId = 2, Date = To, HrSource = "strap", HrSourceFlagged = false },
			],
		};
		var withoutLock = new RunWorkoutGroupDto
		{
			WorkoutType = WorkoutType.Threshold,
			Basis = RunComparisonBasis.Peak,
			Verdict = RunComparisonVerdict.InsufficientData,
			Sessions = [new RunComparisonSessionDto { ActivityId = 3, Date = From, HrSource = "strap", HrSourceFlagged = false }],
		};
		var runs = new RunComparisonsResponse { From = From, To = To, TotalRuns = 3, Groups = [withLock, withoutLock] };

		// Act
		var text = MarkdownReport.Render(Data() with { Runs = runs }, "<version>", Calendar);

		// Assert
		text.ShouldContain("Cad lock min");
		text.ShouldContain("| 2.5 |");
	}

	[Fact]
	public void RenderShouldKeepTheDeltaRowAlignedWhenTheZ2FlagColumnAppears()
	{
		// Arrange: a flagged group whose deltas exist; the delta row needs its dash under "Z2 flag".
		var group = new RunWorkoutGroupDto
		{
			WorkoutType = WorkoutType.LongZ2,
			Basis = RunComparisonBasis.SteadyState,
			Verdict = RunComparisonVerdict.InsufficientData,
			Sessions =
			[
				new RunComparisonSessionDto { ActivityId = 1, Date = From, HrSource = "strap", HrSourceFlagged = false, Z2ComplianceFlag = "planned Z2, Z4 1 min (limit 0)" },
				new RunComparisonSessionDto { ActivityId = 2, Date = To, HrSource = "strap", HrSourceFlagged = false },
			],
			Deltas = new RunComparisonDeltaDto
			{
				WindowSize = 3,
				FirstFrom = From,
				FirstTo = From,
				LastFrom = To,
				LastTo = To,
			},
		};
		var runs = new RunComparisonsResponse { From = From, To = To, TotalRuns = 2, Groups = [group] };

		// Act
		var text = MarkdownReport.Render(Data() with { Runs = runs }, "<version>", Calendar);

		// Assert
		var section = text[text.IndexOf("## Run Workout Comparison", StringComparison.Ordinal)..];
		var lines = section.Split('\n');
		var header = lines.First(l => l.StartsWith("| Date", StringComparison.Ordinal)).Split('|')[1..^1];
		var deltaRow = lines.First(l => l.StartsWith("| Δ median", StringComparison.Ordinal)).Split('|')[1..^1];
		deltaRow.Length.ShouldBe(header.Length);
		deltaRow[header.ToList().IndexOf(" Z2 flag ")].Trim().ShouldBe("—");
	}

	[Fact]
	public void RenderShouldPrintTheDeltaRowSignedWithPaceAndSplitsInSeconds()
	{
		// Arrange
		var group = new RunWorkoutGroupDto
		{
			WorkoutType = WorkoutType.Threshold,
			Basis = RunComparisonBasis.Peak,
			Verdict = RunComparisonVerdict.InsufficientData,
			Sessions = [new RunComparisonSessionDto { ActivityId = 1, Date = From, HrSource = "wrist", HrSourceFlagged = false, AvgPaceSPerKm = 330m }],
			Deltas = new RunComparisonDeltaDto
			{
				WindowSize = 1,
				FirstFrom = From,
				FirstTo = From,
				LastFrom = To,
				LastTo = To,
				AvgPaceSPerKm = 4.4m,
				Fastest1kS = -0.4m,
				Fastest5kS = 0.0m,
				AvgHrBpm = 2m,
				MaxHrBpm = -2m,
				Z4Min = 5.1m,
				AvgRespiration = -0.5m,
				AvgPowerW = null,
				WPerBpm = 0.05m,
				TrainingLoad = 3m,
			},
		};
		var runs = new RunComparisonsResponse { From = From, To = To, TotalRuns = 1, Groups = [group] };

		// Act
		var text = MarkdownReport.Render(Data() with { Runs = runs }, "<version>", Calendar);

		// Assert
		text.ShouldContain("| Δ median (window 1) | — | +4.4 s/km | -0.4 s | 0.0 s | +2.0 | -2.0 | +5.1 | -0.5 | — | +0.05 | — | +3.0 | — |");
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
			PlannedSessionsPerWeek = 0,
			PlannedSessions = 0m,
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
	public void RenderShouldPrintTheWeeklyDigestAfterTheWeeklyTable()
	{
		// Arrange: the digest is computed from real weeks, so the fixture text is the digest's own text
		var weeks = new List<WeeklyRollupDto>
		{
			DigestWeek(new DateOnly(2026, 11, 2), hrv: 50m, totalLoad: 100m),
			DigestWeek(new DateOnly(2026, 11, 9), hrv: 50m, totalLoad: 100m),
			DigestWeek(new DateOnly(2026, 11, 16), hrv: 50m, totalLoad: 100m),
			DigestWeek(new DateOnly(2026, 11, 23), hrv: 50m, totalLoad: 100m),
			DigestWeek(new DateOnly(2026, 11, 30), hrv: 60m, totalLoad: 200m),
		};
		var (digestWeekStart, digest) = WeeklyDigest.Calculate(weeks, []);
		var weekly = new WeeklyResponse
		{
			From = From,
			To = To,
			Weeks = [DigestWeek(From, days: 3)],
			DigestWeekStart = digestWeekStart,
			Digest = digest,
		};

		// Act
		var text = MarkdownReport.Render(Data() with { Weekly = weekly }, "<version>", Calendar);

		// Assert
		var lines = text.Split('\n');
		var heading = lines.IndexOf("## Weekly Digest");
		heading.ShouldBeGreaterThan(lines.IndexOf("## Weekly Summary"));
		lines[heading..(heading + 4)].ShouldBe(["## Weekly Digest", string.Empty, $"**Week of {digestWeekStart:yyyy-MM-dd}:**", string.Empty]);
		var observation = digest.ShouldHaveSingleItem();
		lines.ShouldContain($"- {observation.Text}");
	}

	// passes-at-base: pins that an empty digest prints no section
	[Fact]
	public void RenderShouldPrintNoWeeklyDigestSectionWhenTheDigestIsEmpty()
	{
		// Act
		var text = MarkdownReport.Render(Data(), "<version>", Calendar);

		// Assert
		text.ShouldNotContain("Weekly Digest");
		text.ShouldNotContain("Week of");
	}

	[Fact]
	public void RenderShouldPrintNoWeekOfLineWhenDigestWeekStartIsNull()
	{
		// Arrange: the load observation is computed from real weeks, so the fixture text is the digest's own text
		var weeks = new List<WeeklyRollupDto>
		{
			DigestWeek(new DateOnly(2026, 11, 2), totalLoad: 100m),
			DigestWeek(new DateOnly(2026, 11, 9), totalLoad: 100m),
			DigestWeek(new DateOnly(2026, 11, 16), totalLoad: 100m),
			DigestWeek(new DateOnly(2026, 11, 23), totalLoad: 100m),
			DigestWeek(new DateOnly(2026, 11, 30), totalLoad: 200m),
		};
		var (_, digest) = WeeklyDigest.Calculate(weeks, []);
		var weekly = new WeeklyResponse
		{
			From = From,
			To = To,
			Weeks = [],
			DigestWeekStart = null,
			Digest = digest,
		};

		// Act
		var text = MarkdownReport.Render(Data() with { Weekly = weekly }, "<version>", Calendar);

		// Assert
		text.ShouldContain("## Weekly Digest");
		text.ShouldNotContain("Week of");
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
			"## Activities",
		]);
		text.ShouldContain("**Version:** <version>");
		text.ShouldContain("**Generated:** 2026-12-10 14:03 -08:00 (America/Los_Angeles)");
		text.ShouldContain("_No data in range._");
	}

	[Fact]
	public void RenderShouldPrintOneTablePerActivityKindWithAMissingValueAsADashAndAnEscapedExerciseName()
	{
		// Arrange
		var morning = new DateTime(2026, 12, 7, 7, 30, 0, DateTimeKind.Unspecified);
		var evening = new DateTime(2026, 12, 7, 18, 0, 0, DateTimeKind.Unspecified);
		var activities = new ActivitiesResponse
		{
			From = From,
			To = To,
			Activities =
			[
				new ActivityDto { ActivityId = 1, Date = From, StartTimeLocal = morning, Kind = ActivityKind.Run, TypeKey = "running", WorkoutType = "longZ2", HrSource = "strap", DistanceM = 12345m, DurationS = 3900m, MovingS = 3850m, AvgPaceSPerKm = 325m, ElevationGainM = 55.5m, AvgHrBpm = 150, MaxHrBpm = 170, Fastest1kS = 290m, AerobicTe = 3.5m, TrainingLoad = 120.5m, Z1Min = 1.5m, Exercises = [] },
				new ActivityDto
				{
					ActivityId = 2,
					Date = From,
					StartTimeLocal = morning,
					Kind = ActivityKind.Strength,
					TypeKey = "strength_training",
					HrSource = "unknown",
					DurationS = 3600m,
					Sets = 6,
					Reps = 54,
					TonnageKg = 3720m,
					AvgHrBpm = 112,
					MaxHrBpm = 141,
					AnaerobicTe = 1.0m,
					TrainingLoad = 40m,
					Exercises = [new ActivityExerciseDto { Exercise = "Row | Cable", Sets = 2, Reps = 20, MaxWeightKg = 35m }, new ActivityExerciseDto { Exercise = "Pull Up", Sets = 3 }],
				},
				new ActivityDto { ActivityId = 3, Date = From, StartTimeLocal = evening, Kind = ActivityKind.Strength, TypeKey = "strength_training", HrSource = "unknown", Exercises = [] },
				new ActivityDto { ActivityId = 4, Date = From.AddDays(1), StartTimeLocal = morning.AddDays(1), Kind = ActivityKind.Swim, TypeKey = "lap_swimming", HrSource = "unknown", DistanceM = 1500m, DurationS = 2400m, AvgPaceSPerKm = 1250m, Exercises = [] },
				new ActivityDto { ActivityId = 5, Date = To, StartTimeLocal = morning.AddDays(2), Kind = ActivityKind.Other, TypeKey = "hiking", HrSource = "unknown", Exercises = [] },
			],
		};

		// Act
		var text = MarkdownReport.Render(Data() with { Activities = activities }, "<version>", Calendar);

		// Assert
		var lines = text.Split('\n');
		lines.ShouldContain("### Runs (1)");
		lines.ShouldContain("### Strength (2)");
		lines.ShouldContain("### Swims (1)");
		lines.ShouldContain("### Other (1)");
		lines.ShouldContain("| Date | Start | Workout | Dist km | Duration | Moving | Avg Pace /km | Elev m | Avg HR | Max HR | Resp | Avg Pwr | W/bpm | Decoupling % | Fast 1km | Fast 5km | Aerobic TE | Anaer TE | Load | HR source | Zones min |");
		lines.ShouldContain("|" + string.Concat(Enumerable.Repeat(" :-- |", 3)) + string.Concat(Enumerable.Repeat(" ---: |", 16)) + " :-- | :-- |");
		lines.ShouldContain("| 2026-12-07 | 07:30 | longZ2 | 12.35 | 1:05 | 1:04 | 5:25 | 55.5 | 150 | 170 | — | — | — | — | 4:50 | — | 3.5 | — | 120.5 | strap | 1.5/—/—/—/— |");
		lines.ShouldContain("| 2026-12-07 | 07:30 | 1:00 | — | 6 | 54 | 3720 | 112 | 141 | — | 1.0 | 40 | unknown | — |");
		lines.ShouldContain("| 2026-12-07 | 18:00 | — | — | — | — | — | — | — | — | — | — | unknown | — |");
		lines.ShouldContain("**Exercises (2026-12-07 07:30):** Row \\| Cable 2×10 @ 35 kg; Pull Up 3×— BW");
		lines.Count(l => l.StartsWith("**Exercises (", StringComparison.Ordinal)).ShouldBe(1);
		lines.ShouldContain("| 2026-12-08 | 07:30 | lap_swimming | 1500 | 0:40 | — | 20:50 | — | — | — | — | — | unknown | — |");
		lines.ShouldContain("| 2026-12-09 | 07:30 | hiking | — | — | — | — | — | — | — | — | — | — | unknown | — |");
	}

	[Fact]
	public void RenderShouldPrintOnlyTheNoDataLineUnderTheActivitiesHeadingWithoutActivities()
	{
		// Arrange / Act
		var text = MarkdownReport.Render(Data(), "<version>", Calendar);

		// Assert
		text.ShouldEndWith("## Activities\n\n_No data in range._\n");
		text.ShouldNotContain("### Runs (");
	}

	[Fact]
	public void RenderShouldPrintPlannedVsDoneAndComplianceInTheStrengthSummaryLine()
	{
		// Arrange
		var strength = new StrengthResponse
		{
			From = From,
			To = To,
			Sessions = 3,
			SpanDays = 30,
			SessionsPerWeek = 0.7m,
			PlannedSessionsPerWeek = 3,
			PlannedSessions = 12.9m,
			CompliancePercent = 23.3m,
			Routines = [new StrengthRoutineDto { Routine = "A", Sessions = [new StrengthSessionDto { ActivityId = 1, Date = From }], Exercises = [] }],
		};

		// Act
		var text = MarkdownReport.Render(Data() with { Strength = strength }, "<version>", Calendar);

		// Assert
		text.ShouldContain("**Planned:** 3 of 12.9 sessions (3 per week), 23.3% done");
	}

	[Fact]
	public void RenderShouldPrintDoneOverPlannedStrengthAndTheTemplateColumnAndKeepUnscoredWeeksInProgress()
	{
		// Arrange: one scored week meeting two of three slots and one week the range has not finished.
		var scored = new WeeklyRollupDto
		{
			WeekStart = new DateOnly(2026, 11, 30),
			From = new DateOnly(2026, 11, 30),
			To = new DateOnly(2026, 12, 6),
			Days = 7,
			DaysWithData = 7,
			Wellness = new WeeklyWellnessDto(),
			Training = new WeeklyTrainingDto { RunSessions = 1, RunDistanceKm = 10m, RunTimeS = 3600m, StrengthSessions = 2, SwimSessions = 0, SwimDistanceM = 0m, TotalLoad = 100m },
			Adherence = new WeeklyAdherenceDto { QualityRuns = 1, PlannedQualityRuns = 1, LongRuns = 0, CompliantLongRuns = 0, PlannedLongRuns = 1, StrengthSessions = 2, PlannedStrengthMin = 2, PlannedStrengthSessions = 3, SlotsMet = 2, SlotsTotal = 3 },
			Body = new WeeklyBodyDto(),
		};
		var weekly = new WeeklyResponse { From = From, To = To, Weeks = [scored, DigestWeek(new DateOnly(2026, 12, 7))], Digest = [] };

		// Act
		var text = MarkdownReport.Render(Data() with { Weekly = weekly }, "<version>", Calendar);

		// Assert
		text.ShouldContain("2/3 | 2/3");
		text.ShouldContain("in progress");
	}

	private static WeeklyRollupDto DigestWeek(DateOnly monday, decimal? hrv = null, decimal totalLoad = 0m, int days = 7) => new()
	{
		WeekStart = monday,
		From = monday,
		To = monday.AddDays(days - 1),
		Days = days,
		DaysWithData = days,
		Wellness = new WeeklyWellnessDto { HrvLastNightMs = hrv },
		Training = new WeeklyTrainingDto { RunSessions = 0, RunDistanceKm = 0m, RunTimeS = 0m, StrengthSessions = 0, SwimSessions = 0, SwimDistanceM = 0m, TotalLoad = totalLoad },
		Body = new WeeklyBodyDto(),
	};

	private static ExportData Data()
	{
		var signal = new ThrottleSignalDto { Verdict = ThrottleVerdict.NoData, BaselineCount = 0 };
		var shortSleep = new ThrottleShortSleepDto { Verdict = ThrottleVerdict.NoData, NightsInWindow = 0 };
		var hrvFalling = new ThrottleHrvFallingDto { Verdict = ThrottleVerdict.NoData };
		var day = new ThrottleDayDto { Date = To, Condition = ThrottleCondition.Unknown, Hrv = signal, Sleep = signal, Readiness = signal, ShortSleep = shortSleep, HrvFalling = hrvFalling };
		return new ExportData(
			From,
			To,
			new DateTimeOffset(2026, 12, 10, 22, 3, 0, TimeSpan.Zero),
			day,
			[day],
			new SummaryResponse { From = From, To = To, Days = 3, DaysWithData = 0, Vo2Max = new Vo2RangeDto(), RunSessions = 0, RunDistanceKm = 0m, RunTimeS = 0m, StrengthSessions = 0, SwimSessions = 0, TotalLoad = 0m },
			new WeeklyResponse { From = From, To = To, Weeks = [], Digest = [] },
			[],
			[],
			new RunComparisonsResponse { From = From, To = To, TotalRuns = 0, Groups = [] },
			new StrengthResponse { From = From, To = To, Sessions = 0, SpanDays = 3, PlannedSessionsPerWeek = 0, PlannedSessions = 0m, Routines = [] },
			new ActivitiesResponse { From = From, To = To, Activities = [] });
	}
}
