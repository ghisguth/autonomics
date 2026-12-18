using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;

using Autonomics.Models;

namespace Autonomics.ReadModels;

/// <summary>
/// Renders <see cref="ExportData"/> as one Markdown report for an agent chat. It only formats: every number is the one the read routes return.
/// Numbers print as the DTO holds them (invariant culture), a missing value is <c>—</c>, and units live in the headers.
/// The run comparison's change row is signed, as the Runs page prints it.
/// </summary>
public static class MarkdownReport
{
	private const string Dash = "—";
	private const string NoData = "_No data in range._";
	private const string InProgress = "in progress";

	private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

	private static readonly Dictionary<int, string> TrainingStatuses = new()
	{
		[0] = "No Status",
		[1] = "Not Enough Data",
		[2] = "Overreaching",
		[3] = "Recovery",
		[4] = "Maintaining",
		[5] = "Productive",
		[6] = "Peaking",
		[7] = "Tapering",
		[8] = "Unproductive",
		[9] = "Detraining",
	};

	private static readonly Dictionary<int, string> FitnessTrends = new()
	{
		[1] = "Declining",
		[2] = "Maintaining",
		[3] = "Improving",
	};

	/// <summary>Renders the report: UTF-16 text with LF line endings and one trailing line feed.</summary>
	/// <param name="data">The parts of the export.</param>
	/// <param name="version">The application version to print.</param>
	/// <param name="calendar">The calendar whose zone the generation time is printed in.</param>
	/// <returns>The Markdown text.</returns>
	public static string Render(ExportData data, string version, LocalCalendar calendar)
	{
		ArgumentNullException.ThrowIfNull(data);
		ArgumentNullException.ThrowIfNull(calendar);
		var output = new StringBuilder();
		var days = data.To.DayNumber - data.From.DayNumber + 1;
		Line(output, "# Health & Fitness Progress Report");
		Line(output);
		Line(output, $"**Range:** {Day(data.From)} to {Day(data.To)} ({days.ToString(Invariant)} days)");
		Line(output, $"**Generated:** {calendar.ToLocal(data.GeneratedAt).ToString("yyyy-MM-dd HH:mm zzz", Invariant)} ({calendar.ZoneId})");
		Line(output, $"**Version:** {Text(version)}");
		Line(output);
		Line(output, "Units: ms, bpm, brpm, kg, cm, km; paces and splits m:ss; durations h:mm; `—` no data; `BW` body weight; `*` outlier.");
		Throttle(output, data);
		Summary(output, data.Summary);
		Weekly(output, data.Weekly);
		Digest(output, data.Weekly);
		Vo2(output, data.Days);
		TrainingLoad(output, data.Days);
		Hrv(output, data.Days);
		Sleep(output, data.Days);
		Cardio(output, data.Days);
		Energy(output, data.Days);
		Body(output, data.Body);
		Runs(output, data.Runs);
		Strength(output, data.Strength);
		Activities(output, data.Activities);
		return output.ToString().TrimEnd('\n') + "\n";
	}

	private static void Throttle(StringBuilder output, ExportData data)
	{
		Heading(output, "## Readiness Throttle");
		var today = data.Today;
		Line(output, $"### Today ({Day(today.Date)})");
		Line(output);
		Line(output, $"**Condition:** {Name(today.Condition)}");
		Line(output, $"**Directive:** {Text(today.Directive)}");
		Line(output, $"**Short sleep:** {Name(today.ShortSleep.Verdict)}, shortest night {Duration(today.ShortSleep.ShortestSleepS)}, {Number(today.ShortSleep.NightsInWindow)} nights with data");
		Line(output, $"**HRV falling:** {Name(today.HrvFalling.Verdict)}, prev {Number(today.HrvFalling.PreviousValue)}, drop limit {Number(today.HrvFalling.DropThreshold)}, last night {Number(today.HrvFalling.LastNightMs)}");
		Line(output);
		Table(
			output,
			["Signal", "Verdict", "Value", "Baseline", "Threshold", "Baseline days"],
			[Signal("HRV", today.Hrv), Signal("Sleep", today.Sleep), Signal("Readiness", today.Readiness)]);
		Line(output, "### Per day");
		Line(output);
		Table(
			output,
			["Date", "Condition", "HRV ms", "HRV verdict", "Sleep score", "Sleep verdict", "Readiness", "Readiness verdict", "Short sleep", "HRV falling"],
			data.ThrottleDays.Select(d => new[] { Day(d.Date), Name(d.Condition), Number(d.Hrv.Value), Name(d.Hrv.Verdict), Number(d.Sleep.Value), Name(d.Sleep.Verdict), Number(d.Readiness.Value), Name(d.Readiness.Verdict), Name(d.ShortSleep.Verdict), Name(d.HrvFalling.Verdict) }));
	}

	private static string[] Signal(string name, ThrottleSignalDto signal) =>
		[name, Name(signal.Verdict), Number(signal.Value), Number(signal.Baseline), Number(signal.Threshold), signal.BaselineCount.ToString(Invariant)];

	private static void Summary(StringBuilder output, SummaryResponse summary)
	{
		Heading(output, "## Executive Summary");
		var vo2 = summary.Vo2Max;
		var vo2Text = vo2.First is null && vo2.Latest is null
			? Dash
			: $"{Number(vo2.First)} ({Day(vo2.FirstDate)}) → {Number(vo2.Latest)} ({Day(vo2.LatestDate)}), change {Number(vo2.Change)}";
		Table(
			output,
			["Metric", "Value"],
			[
				["Days with data / days", $"{summary.DaysWithData.ToString(Invariant)} / {summary.Days.ToString(Invariant)}"],
				["VO2 Max", vo2Text],
				["Avg HRV last night (ms)", Number(summary.HrvLastNightMsAvg)],
				["Avg resting HR (bpm)", Number(summary.RestingHrBpmAvg)],
				["Avg sleep score", Number(summary.SleepScoreAvg)],
				["Avg readiness score", Number(summary.ReadinessScoreAvg)],
				["Avg stress", Number(summary.StressAvg)],
				["Run sessions", Number(summary.RunSessions)],
				["Run distance (km)", Number(summary.RunDistanceKm)],
				["Run time (h:mm)", Duration(summary.RunTimeS)],
				["Strength sessions", Number(summary.StrengthSessions)],
				["Swim sessions", Number(summary.SwimSessions)],
				["Total load", Number(summary.TotalLoad)],
			]);
	}

	private static void Weekly(StringBuilder output, WeeklyResponse weekly)
	{
		Heading(output, "## Weekly Summary");
		Table(
			output,
			["Week (Mon)", "Days", "VO2 Max", "Avg HRV", "Avg RHR", "Sleep Total", "Avg Readiness", "Run km", "Runs", "Strength", "Template", "Swim m", "Total Load"],
			weekly.Weeks.Select(w => new[]
			{
				Day(w.WeekStart),
				Number(w.Days),
				Number(w.Wellness.Vo2Max),
				Number(w.Wellness.HrvLastNightMs),
				Number(w.Wellness.RestingHrBpm),
				Duration(w.Wellness.SleepS),
				Number(w.Wellness.ReadinessScore),
				Number(w.Training.RunDistanceKm),
				Number(w.Training.RunSessions),
				w.Adherence is { PlannedStrengthSessions: > 0 } ? $"{w.Training.StrengthSessions}/{w.Adherence.PlannedStrengthSessions}" : Number(w.Training.StrengthSessions),
				w.Adherence is { } adherence ? $"{adherence.SlotsMet}/{adherence.SlotsTotal}" : InProgress,
				Number(w.Training.SwimDistanceM),
				Number(w.Training.TotalLoad),
			}));
	}

	/// <summary>The digest week's observations of <c>GET /api/weekly</c>, printed verbatim as one bullet each; an empty digest prints nothing, so a quiet week's report is unchanged.</summary>
	private static void Digest(StringBuilder output, WeeklyResponse weekly)
	{
		if (weekly.Digest.Count == 0)
		{
			return;
		}

		Heading(output, "## Weekly Digest");
		if (weekly.DigestWeekStart is { } week)
		{
			Line(output, $"**Week of {Day(week)}:**");
			Line(output);
		}

		foreach (var observation in weekly.Digest)
		{
			Line(output, $"- {Text(observation.Text)}");
		}
	}

	private static void Vo2(StringBuilder output, IReadOnlyList<DailyWellnessDto> days)
	{
		Heading(output, "## VO2 Max & Training Status");
		Table(
			output,
			["Date", "VO2 Max", "Fitness Age", "Fitness Trend", "Training Status", "ACWR"],
			days.Select(d => new[] { Day(d.Date), Number(d.Vo2Max), Number(d.FitnessAge), Label(d.FitnessTrend, FitnessTrends), Label(d.TrainingStatus, TrainingStatuses), Number(d.Acwr) }));
	}

	private static void TrainingLoad(StringBuilder output, IReadOnlyList<DailyWellnessDto> days)
	{
		Heading(output, "## Training Load (Monthly Cumulative)");
		Table(
			output,
			["Date", "Low Aerobic", "High Aerobic", "Anaerobic"],
			days.Select(d => new[] { Day(d.Date), Number(d.LoadAerobicLow), Number(d.LoadAerobicHigh), Number(d.LoadAnaerobic) }));
	}

	private static void Hrv(StringBuilder output, IReadOnlyList<DailyWellnessDto> days)
	{
		Heading(output, "## HRV & Recovery");
		Table(
			output,
			["Date", "HRV Last Night", "HRV 7d Avg", "Status", "Readiness Score", "Recovery (h)"],
			days.Select(d => new[] { Day(d.Date), Number(d.HrvLastNightMs), Number(d.Hrv7dAvgMs), Text(d.HrvStatus), Number(d.ReadinessScore), Number(d.RecoveryTimeH) }));
	}

	private static void Sleep(StringBuilder output, IReadOnlyList<DailyWellnessDto> days)
	{
		Heading(output, "## Sleep — Daily Detail");
		Table(
			output,
			["Date", "Score", "Total (h:mm)", "Deep %", "REM %", "SpO2 %", "Sleep Stress"],
			days.Select(d => new[] { Day(d.Date), Number(d.SleepScore), Duration(d.SleepS), Number(d.SleepDeepPercent), Number(d.SleepRemPercent), Number(d.Spo2SleepAvgPercent), Number(d.SleepStressAvg) }));
	}

	private static void Cardio(StringBuilder output, IReadOnlyList<DailyWellnessDto> days)
	{
		Heading(output, "## Cardiovascular & Vital Signs");
		Table(
			output,
			["Date", "RHR", "Max HR", "Blood Pressure", "SpO2 Avg", "SpO2 Low", "Wake Resp", "Sleep Resp", "Stress Avg"],
			days.Select(d => new[]
			{
				Day(d.Date),
				Number(d.RestingHrBpm),
				Number(d.MaxHrBpm),
				d.BpSystolic is null && d.BpDiastolic is null ? Dash : $"{Number(d.BpSystolic)}/{Number(d.BpDiastolic)}",
				Number(d.Spo2AvgPercent),
				Number(d.Spo2LowestPercent),
				Number(d.RespirationWakingAvg),
				Number(d.RespirationSleepAvg),
				Number(d.StressAvg),
			}));
	}

	private static void Energy(StringBuilder output, IReadOnlyList<DailyWellnessDto> days)
	{
		Heading(output, "## Energy, Activity & Hydration");
		Table(
			output,
			["Date", "BB Charged", "BB Drained", "Steps", "Vigorous min", "Active kcal", "BMR kcal", "Hydration mL", "Sweat Loss mL"],
			days.Select(d => new[] { Day(d.Date), Number(d.BodyBatteryCharged), Number(d.BodyBatteryDrained), Number(d.Steps), Number(d.VigorousMinutes), Number(d.ActiveKcal), Number(d.BmrKcal), Number(d.HydrationMl), Number(d.SweatLossMl) }));
	}

	private static void Body(StringBuilder output, IReadOnlyList<BodyMeasurementDto> body)
	{
		Heading(output, "## Body Composition");
		Line(output, "### Smart Scale Composition");
		Line(output);
		Table(
			output,
			["Date", "Weight", "BMI", "Body Fat %", "Subcut Fat %", "Lean (fat-free) kg", "Muscle kg", "Skeletal Muscle %", "Bone kg", "Visceral Fat", "Water %", "Protein %", "Metabolic Age"],
			body.Where(b => b.Kind == FitIndexKind.Scale).Select(b => new[]
			{
				Moment(b.MeasuredLocal),
				Number(b.WeightKg),
				Number(b.Bmi),
				Number(b.BodyFatPercent),
				Number(b.SubcutaneousFatPercent),
				Number(b.FatFreeKg),
				Number(b.MuscleMassKg),
				Number(b.SkeletalMusclePercent),
				Number(b.BoneMassKg),
				Number(b.VisceralFat),
				Number(b.BodyWaterPercent),
				Number(b.ProteinPercent),
				Number(b.MetabolicAge),
			}));
		Line(output, "### Body Circumference Measurements (Tape)");
		Line(output);
		Table(
			output,
			["Date", "Waist", "Abdomen", "Hip", "WHR", "Chest", "Shoulder", "Neck", "Biceps L", "Biceps R", "Thigh L", "Thigh R", "Calf L", "Calf R"],
			body.Where(b => b.Kind == FitIndexKind.Tape).Select(b => new[]
			{
				Moment(b.MeasuredLocal),
				Number(b.WaistCm),
				Number(b.AbdomenCm),
				Number(b.HipCm),
				Number(b.WaistHipRatio),
				Number(b.ChestCm),
				Number(b.ShoulderCm),
				Number(b.NeckCm),
				Number(b.BicepsLeftCm),
				Number(b.BicepsRightCm),
				Number(b.ThighLeftCm),
				Number(b.ThighRightCm),
				Number(b.CalfLeftCm),
				Number(b.CalfRightCm),
			}));
	}

	private static void Runs(StringBuilder output, RunComparisonsResponse runs)
	{
		Heading(output, "## Run Workout Comparison (like-for-like)");
		if (runs.Groups.Count == 0)
		{
			Line(output, NoData);
			Line(output);
			return;
		}

		foreach (var group in runs.Groups)
		{
			// A routed long Z2 group names its route (the display name only); Flat keeps the heading on one line.
			var route = group.Route is { } name ? $" — {Flat(name)}" : string.Empty;
			Line(output, $"### {Name(group.WorkoutType)}{route} ({group.Sessions.Count.ToString(Invariant)} sessions)");
			Line(output);

			// The excluded-minutes column appears only when a session actually lost seconds to cadence lock, and the Z2 flag only when a planned long Z2 run broke its ceiling.
			var lockColumn = group.Sessions.Any(s => s.CadenceLockExcludedMin is > 0);
			var flagColumn = group.Sessions.Any(s => s.Z2ComplianceFlag is not null);
			var rows = group.Sessions.Select(s =>
			{
				var cells = new List<string>
				{
					Day(s.Date),
					Number(s.DistanceKm),
					Clock(s.AvgPaceSPerKm),
					Clock(s.Fastest1kS),
					Clock(s.Fastest5kS),
					Number(s.AvgHrBpm),
					Number(s.MaxHrBpm),
					Number(s.Z4Min),
					Number(s.AvgRespiration),
					Number(s.AvgPowerW),
					Number(s.WPerBpm),
					Number(s.DecouplingPercent),
					Number(s.TrainingLoad),
				};
				if (lockColumn)
				{
					cells.Add(Number(s.CadenceLockExcludedMin));
				}

				if (flagColumn)
				{
					cells.Add(Text(s.Z2ComplianceFlag));
				}

				cells.Add(s.HrSourceFlagged ? $"{Text(s.HrSource)} (no strap)" : Text(s.HrSource));
				return cells.ToArray();
			}).ToList();
			if (group.Deltas is { } deltas)
			{
				var cells = new List<string>
				{
					$"Δ median (window {deltas.WindowSize.ToString(Invariant)})",
					Dash,
					Signed(deltas.AvgPaceSPerKm, unit: " s/km"),
					Signed(deltas.Fastest1kS, unit: " s"),
					Signed(deltas.Fastest5kS, unit: " s"),
					Signed(deltas.AvgHrBpm),
					Signed(deltas.MaxHrBpm),
					Signed(deltas.Z4Min),
					Signed(deltas.AvgRespiration),
					Signed(deltas.AvgPowerW),
					Signed(deltas.WPerBpm, 2),
					Dash,
					Signed(deltas.TrainingLoad),
				};
				if (lockColumn)
				{
					cells.Add(Dash);
				}

				if (flagColumn)
				{
					cells.Add(Dash);
				}

				cells.Add(Dash);
				rows.Add([.. cells]);
			}

			var header = new List<string> { "Date", "Dist km", "Avg Pace", "Fast 1km", "Fast 5km", "Avg HR", "Max HR", "Z4 min", "Resp", "Avg Pwr", "W/bpm", "Decoupling %", "Load" };
			if (lockColumn)
			{
				header.Add("Cad lock min");
			}

			if (flagColumn)
			{
				header.Add("Z2 flag");
			}

			header.Add("HR source");
			Table(output, header, rows);
			var summary = group.VerdictSummary is null ? string.Empty : $" — {Text(group.VerdictSummary)}";
			Line(output, $"**Verdict:** {Name(group.Verdict)}{summary}");
			Line(output);
		}
	}

	private static void Strength(StringBuilder output, StrengthResponse strength)
	{
		Heading(output, "## Strength Training — Progression by Routine");
		if (strength.Routines.Count == 0)
		{
			Line(output, NoData);
			Line(output);
			return;
		}

		Line(output, $"**Sessions:** {strength.Sessions.ToString(Invariant)} over {strength.SpanDays.ToString(Invariant)} days, {Number(strength.SessionsPerWeek)} per week, total tonnage {Number(strength.TotalTonnageKg)} kg, {Number(strength.SetsPerWeek)} sets per week, {Number(strength.WorkMinutesPerWeek)} work min per week");
		if (strength.PlannedSessionsPerWeek > 0 && strength.CompliancePercent is { } compliance)
		{
			Line(output, $"**Planned:** {strength.Sessions.ToString(Invariant)} of {Number(strength.PlannedSessions)} sessions ({strength.PlannedSessionsPerWeek.ToString(Invariant)} per week), {Number(compliance)}% done");
		}

		Line(output);
		foreach (var routine in strength.Routines)
		{
			Line(output, $"### {Flat(routine.Routine)} ({routine.Sessions.Count.ToString(Invariant)} sessions)");
			Line(output);
			Table(
				output,
				["Date", "Duration", "Sets", "Reps", "Tonnage kg", "Avg HR", "Max HR", "Anaer TE", "Load"],
				routine.Sessions.Select(s => new[] { Day(s.Date), Duration(s.DurationS), Number(s.Sets), Number(s.Reps), Number(s.TonnageKg), Number(s.AvgHrBpm), Number(s.MaxHrBpm), Number(s.AnaerobicTe), Number(s.TrainingLoad) }));
			var header = new List<string> { "Exercise" };
			header.AddRange(SessionColumns(routine.Sessions));
			header.AddRange(["First third", "Last third", "Δ kg"]);
			Table(
				output,
				header,
				routine.Exercises.Select(e =>
				{
					var row = new List<string> { Text(e.Exercise) };
					row.AddRange(e.Cells.Select(Cell));
					row.AddRange([Number(e.FirstThirdKg), Number(e.LastThirdKg), Number(e.DeltaKg)]);
					return row;
				}));
		}
	}

	private static void Activities(StringBuilder output, ActivitiesResponse activities)
	{
		Heading(output, "## Activities");
		if (activities.Activities.Count == 0)
		{
			Line(output, NoData);
			Line(output);
			return;
		}

		Line(output, "_Not projected, so not listed: calories, cadence, running dynamics, session VO2 max, swim lengths and strokes._");
		Line(output);
		ActivityKindTable(output, "### Runs", activities.Activities, ActivityKind.Run, ["Date", "Start", "Workout", "Dist km", "Duration", "Moving", "Avg Pace /km", "Elev m", "Avg HR", "Max HR", "Resp", "Avg Pwr", "W/bpm", "Decoupling %", "Fast 1km", "Fast 5km", "Aerobic TE", "Anaer TE", "Load", "HR source", "Zones min"], a =>
			[Day(a.Date), Start(a), Text(a.WorkoutType), Kilometres(a), Duration(a.DurationS), Duration(a.MovingS), Clock(a.AvgPaceSPerKm), Number(a.ElevationGainM), Number(a.AvgHrBpm), Number(a.MaxHrBpm), Number(a.AvgRespiration), Number(a.AvgPowerW), Number(a.WPerBpm), Number(a.DecouplingPercent), Clock(a.Fastest1kS), Clock(a.Fastest5kS), Number(a.AerobicTe), Number(a.AnaerobicTe), Number(a.TrainingLoad), Text(a.HrSource), Zones(a)]);
		ActivityKindTable(output, "### Strength", activities.Activities, ActivityKind.Strength, ["Date", "Start", "Duration", "Moving", "Sets", "Reps", "Tonnage kg", "Avg HR", "Max HR", "Aerobic TE", "Anaer TE", "Load", "HR source", "Zones min"], a =>
			[Day(a.Date), Start(a), Duration(a.DurationS), Duration(a.MovingS), Number(a.Sets), Number(a.Reps), Number(a.TonnageKg), Number(a.AvgHrBpm), Number(a.MaxHrBpm), Number(a.AerobicTe), Number(a.AnaerobicTe), Number(a.TrainingLoad), Text(a.HrSource), Zones(a)]);
		foreach (var session in activities.Activities.Where(a => a.Kind == ActivityKind.Strength && a.Exercises.Count > 0))
		{
			Line(output, $"**Exercises ({Day(session.Date)} {Start(session)}):** {string.Join("; ", session.Exercises.Select(Exercise))}");
			Line(output);
		}

		ActivityKindTable(output, "### Swims", activities.Activities, ActivityKind.Swim, ["Date", "Start", "Type", "Dist m", "Duration", "Moving", "Avg Pace /km", "Avg HR", "Max HR", "Aerobic TE", "Anaer TE", "Load", "HR source", "Zones min"], a =>
			[Day(a.Date), Start(a), Text(a.TypeKey), Number(a.DistanceM), Duration(a.DurationS), Duration(a.MovingS), Clock(a.AvgPaceSPerKm), Number(a.AvgHrBpm), Number(a.MaxHrBpm), Number(a.AerobicTe), Number(a.AnaerobicTe), Number(a.TrainingLoad), Text(a.HrSource), Zones(a)]);
		ActivityKindTable(output, "### Other", activities.Activities, ActivityKind.Other, ["Date", "Start", "Type", "Dist km", "Duration", "Moving", "Avg Pace /km", "Elev m", "Avg HR", "Max HR", "Aerobic TE", "Anaer TE", "Load", "HR source", "Zones min"], a =>
			[Day(a.Date), Start(a), Text(a.TypeKey), Kilometres(a), Duration(a.DurationS), Duration(a.MovingS), Clock(a.AvgPaceSPerKm), Number(a.ElevationGainM), Number(a.AvgHrBpm), Number(a.MaxHrBpm), Number(a.AerobicTe), Number(a.AnaerobicTe), Number(a.TrainingLoad), Text(a.HrSource), Zones(a)]);
	}

	/// <summary>One kind's table under its heading; a kind without an activity prints nothing.</summary>
	private static void ActivityKindTable(StringBuilder output, string heading, IReadOnlyList<ActivityDto> activities, ActivityKind kind, string[] header, Func<ActivityDto, string[]> row)
	{
		var rows = activities.Where(a => a.Kind == kind).Select(row).ToList();
		if (rows.Count == 0)
		{
			return;
		}

		Line(output, $"{heading} ({rows.Count.ToString(Invariant)})");
		Line(output);
		Table(output, header, rows);
	}

	private static string Start(ActivityDto activity) => activity.StartTimeLocal.ToString("HH:mm", Invariant);

	private static string Kilometres(ActivityDto activity) => Number(activity.DistanceM is { } metres ? Math.Round(metres / 1000m, 2, MidpointRounding.AwayFromZero) : null);

	private static string Zones(ActivityDto activity) => activity.Z1Min is null && activity.Z2Min is null && activity.Z3Min is null && activity.Z4Min is null && activity.Z5Min is null
		? Dash
		: string.Join('/', new[] { activity.Z1Min, activity.Z2Min, activity.Z3Min, activity.Z4Min, activity.Z5Min }.Select(z => Number(z)));

	/// <summary>One exercise as <c>name sets×reps-per-set @ kg</c>, <c>BW</c> for body weight; reps per set is rounded as in the strength matrix.</summary>
	private static string Exercise(ActivityExerciseDto exercise)
	{
		var volume = exercise.Sets is > 0 and var sets
			? $"{sets.ToString(Invariant)}×{(exercise.Reps is { } reps ? Math.Round((double)reps / sets, MidpointRounding.AwayFromZero).ToString("0", Invariant) : Dash)}"
			: Dash;
		return $"{Text(exercise.Exercise)} {volume} {(exercise.MaxWeightKg is null ? "BW" : "@ " + Number(exercise.MaxWeightKg) + " kg")}";
	}

	/// <summary>The matrix column of each session: its date, with <c>#2</c>, <c>#3</c> for further sessions on the same date.</summary>
	private static IEnumerable<string> SessionColumns(IReadOnlyList<StrengthSessionDto> sessions)
	{
		var seen = new Dictionary<DateOnly, int>();
		foreach (var session in sessions)
		{
			var count = seen.GetValueOrDefault(session.Date) + 1;
			seen[session.Date] = count;
			yield return count == 1 ? Day(session.Date) : $"{Day(session.Date)} #{count.ToString(Invariant)}";
		}
	}

	private static string Cell(StrengthCellDto cell)
	{
		if (!cell.Performed)
		{
			return Dash;
		}

		var times = cell.Sets is > 0 && cell.Reps is { } reps ? $" ×{Math.Round((double)reps / cell.Sets.Value, MidpointRounding.AwayFromZero).ToString("0", Invariant)}" : string.Empty;
		return (cell.MaxWeightKg is null ? "BW" : Number(cell.MaxWeightKg)) + times + (cell.Outlier ? "*" : string.Empty);
	}

	private static void Heading(StringBuilder output, string heading)
	{
		if (output.Length < 2 || output[^2] != '\n')
		{
			Line(output);
		}

		Line(output, heading);
		Line(output);
	}

	private static void Table(StringBuilder output, IReadOnlyList<string> header, IEnumerable<IReadOnlyList<string>> rows)
	{
		var list = rows.ToList();
		if (list.Count == 0)
		{
			Line(output, NoData);
			Line(output);
			return;
		}

		Line(output, "| " + string.Join(" | ", header) + " |");
		Line(output, "|" + string.Concat(header.Select(h => IsNumeric(h) ? " ---: |" : " :-- |")));
		foreach (var row in list)
		{
			Line(output, "| " + string.Join(" | ", row) + " |");
		}

		Line(output);
	}

	private static void Table(StringBuilder output, IReadOnlyList<string> header, IEnumerable<string[]> rows) => Table(output, header, rows.Select(r => (IReadOnlyList<string>)r));

	private static bool IsNumeric(string header) => header is not ("Date" or "Metric" or "Signal" or "Condition" or "Week (Mon)" or "Verdict" or "Status" or "Exercise" or "HR source" or "Start" or "Workout" or "Type" or "Zones min" or "HRV verdict" or "Sleep verdict" or "Readiness verdict" or "Short sleep");

	private static void Line(StringBuilder output, string text = "") => output.Append(text).Append('\n');

	private static string Day(DateOnly date) => date.ToString("yyyy-MM-dd", Invariant);

	private static string Day(DateOnly? date) => date is { } value ? Day(value) : Dash;

	private static string Moment(DateTime moment) => moment.ToString("yyyy-MM-dd HH:mm", Invariant);

	private static string Number(int value) => value.ToString(Invariant);

	private static string Number(int? value) => value is { } v ? v.ToString(Invariant) : Dash;

	private static string Number(decimal? value) => value is { } v ? v.ToString(Invariant) : Dash;

	private static string Number(double? value) => value is { } v ? Math.Round(v, 1, MidpointRounding.AwayFromZero).ToString("0.0", Invariant) : Dash;

	/// <summary>A change with an explicit sign, as the Runs page prints it: <c>+</c> above zero after rounding, a plain zero, fixed digits, then the unit.</summary>
	private static string Signed(decimal? value, int digits = 1, string unit = "")
	{
		if (value is not { } v)
		{
			return Dash;
		}

		var rounded = Math.Round(v, digits, MidpointRounding.AwayFromZero);
		var format = digits == 2 ? "0.00" : "0.0";
		var text = rounded == 0m ? 0m.ToString(format, Invariant) : rounded.ToString(format, Invariant);
		return (rounded > 0m ? "+" : string.Empty) + text + unit;
	}

	private static string Name<TEnum>(TEnum value)
		where TEnum : struct, Enum
	{
		var member = typeof(TEnum).GetField(value.ToString())!;
		return ((JsonStringEnumMemberNameAttribute?)Attribute.GetCustomAttribute(member, typeof(JsonStringEnumMemberNameAttribute)))?.Name ?? value.ToString();
	}

	private static string Label(int? code, Dictionary<int, string> names) => code is { } value ? names.GetValueOrDefault(value) ?? $"Code {value.ToString(Invariant)}" : Dash;

	/// <summary>Seconds as <c>h:mm</c> after rounding to whole seconds; minutes are not rounded up.</summary>
	private static string Duration(decimal? seconds)
	{
		if (seconds is not { } value)
		{
			return Dash;
		}

		var whole = (long)Math.Round(value, MidpointRounding.AwayFromZero);
		var sign = whole < 0 ? "-" : string.Empty;
		whole = Math.Abs(whole);
		return $"{sign}{(whole / 3600).ToString(Invariant)}:{(whole % 3600 / 60).ToString("00", Invariant)}";
	}

	private static string Duration(int? seconds) => Duration((decimal?)seconds);

	/// <summary>Seconds as <c>m:ss</c> after rounding to whole seconds.</summary>
	private static string Clock(decimal? seconds)
	{
		if (seconds is not { } value)
		{
			return Dash;
		}

		var whole = (long)Math.Round(value, MidpointRounding.AwayFromZero);
		var sign = whole < 0 ? "-" : string.Empty;
		whole = Math.Abs(whole);
		return $"{sign}{(whole / 60).ToString(Invariant)}:{(whole % 60).ToString("00", Invariant)}";
	}

	private static string Flat(string value) => value.Replace("\r\n", " ", StringComparison.Ordinal).Replace('\r', ' ').Replace('\n', ' ');

	/// <summary>A text cell: line breaks become spaces and pipes are escaped; <see langword="null"/> or empty is <c>—</c>.</summary>
	private static string Text(string? value) => string.IsNullOrEmpty(value) ? Dash : Flat(value).Replace("|", "\\|", StringComparison.Ordinal);
}
