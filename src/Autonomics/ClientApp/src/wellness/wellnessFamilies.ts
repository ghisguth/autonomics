import type { DailyWellnessDto } from "../api/types";
import type { ChartRange, ChartReference, ChartSeries } from "../components/charts/types";
import { acwrStatusLabel, acwrStatusTone, fitnessTrendLabel, fitnessTrendTone, hrvStatusLabel, hrvStatusTone, loadBalanceFeedbackLabel, trainingStatusLabel, trainingStatusTone, type Tone } from "../format/labels";
import { formatDecimal, formatGrouped, formatWhole } from "../format/number";
import { formatDurationHm, formatLocalDay } from "../format/time";
import { loadCategories } from "./loadCategories";

/** A `daily_wellness` column of the API: every key of the day row but `date`, which is always returned. */
export type WellnessKey = Exclude<keyof DailyWellnessDto, "date">;

/** A chart series read from one column; `divisor` converts the stored unit to the chart's (`sleepS` seconds to hours). */
export interface WellnessSeries extends ChartSeries {
	readonly source: WellnessKey;
	readonly divisor?: number;
	/** The mean of `source` over the trailing calendar days (7 for a week) ending on each day, `null` with fewer than 4 readings in that window. */
	readonly trailingMean?: number;
	/** The peak of `source` over the trailing calendar days (7 for a week) ending on each day, `null` with fewer than 4 readings in that window. */
	readonly trailingMax?: number;
	/** The series is left out of the chart when every value of the range is 0 or missing. */
	readonly hideWhenZero?: boolean;
	/** Colours each point by a text column of its day (`hrvStatus`); the tone and the label are read from that text. */
	readonly status?: { readonly source: WellnessKey; readonly tone: (value: string) => Tone; readonly label: (value: string) => string };
}

/** A per-day band between two columns, stored as Garmin delivers them; `key` is the band's own row key. */
export interface WellnessRange extends ChartRange {
	readonly low: WellnessKey;
	readonly high: WellnessKey;
}

/** What a chart's references may depend on besides the days. */
export interface WellnessContext {
	/** The settings' short sleep threshold, or `null` while it is not known (loading, failed or not a number). */
	readonly shortSleepHours: number | null;
}

export interface WellnessChartSpec {
	readonly title: string;
	/** The one unit of the y axis; every series is in it. */
	readonly unit: string;
	readonly series: readonly WellnessSeries[];
	readonly ranges?: readonly WellnessRange[];
	/** Fixed references on the y axis (the ACWR optimal band, the short sleep line). */
	readonly references?: (context: WellnessContext) => readonly ChartReference[];
	/** A muted note after the header value, from the days (`Basal median 1,712 kcal`), or `null`. */
	readonly note?: (days: readonly DailyWellnessDto[]) => string | null;
	/** The headline ends at the last complete day: `WellnessView` passes the user's today as the chart's `headlineBefore`. */
	readonly completeDaysOnly?: boolean;
	/** Decimals of the headline average; 0 for a whole-number metric like bpm. */
	readonly headlineAvgDecimals?: number;
	/** The chart takes both columns of the grid. */
	readonly wide?: boolean;
}

export interface WellnessColumn {
	readonly key: WellnessKey;
	/** The short header text; the unit goes in `unit`. */
	readonly header: string;
	/** The unit, drawn under the header. */
	readonly unit?: string;
	readonly format: (value: number | string) => string;
	/** Numbers are right aligned; the decoded status labels and `hrvStatus` are text. */
	readonly text?: boolean;
	/** A status column: the formatted value is shown as a chip in this tone. */
	readonly tone?: (value: number | string) => Tone;
}

export interface WellnessFamily {
	readonly id: string;
	readonly label: string;
	readonly charts: readonly WellnessChartSpec[];
	readonly columns: readonly WellnessColumn[];
	/** A line of text above the charts from the days, or `null` when there is nothing to say. */
	readonly caption?: (days: readonly DailyWellnessDto[]) => string | null;
	/** A zero is no reading: the hide-days filter treats it like a missing value (acclimation reports 0 when nothing is tracked). */
	readonly zeroIsEmpty?: boolean;
}

function num(format: (value: number) => string): (value: number | string) => string {
	return (value) => (typeof value === "number" ? format(value) : value);
}

const decimal = num((v) => formatDecimal(v));
const two = num((v) => formatDecimal(v, 2));
const whole = num(formatWhole);
const grouped = num((v) => formatGrouped(v, 0));
const duration = num(formatDurationHm);
function text(format: (value: string) => string): (value: number | string) => string {
	return (value) => format(String(value));
}

const hrvStatus = (value: number | string) => hrvStatusLabel(String(value));

function toneOfCode(tone: (code: number) => Tone): (value: number | string) => Tone {
	return (value) => (typeof value === "number" ? tone(value) : "neutral");
}

function line(source: WellnessKey, label: string, color: ChartSeries["color"], divisor?: number): WellnessSeries {
	return { key: source, source, label, color, kind: "line", divisor };
}

function dottedLine(source: WellnessKey, label: string, color: ChartSeries["color"]): WellnessSeries {
	return { ...line(source, label, color), dots: true };
}

function dashedLine(source: WellnessKey, label: string, color: ChartSeries["color"]): WellnessSeries {
	return { ...line(source, label, color), dashed: true };
}

function point(source: WellnessKey, label: string, color: ChartSeries["color"]): WellnessSeries {
	return { key: source, source, label, color, kind: "point" };
}

function mutedPoint(source: WellnessKey, label: string, color: ChartSeries["color"]): WellnessSeries {
	return { ...point(source, label, color), muted: true };
}

function statusPoint(source: WellnessKey, label: string, color: ChartSeries["color"], status: WellnessSeries["status"]): WellnessSeries {
	return { key: source, source, label, color, kind: "point", status };
}

function range(key: string, label: string, low: WellnessKey, high: WellnessKey, tone: ChartRange["tone"]): WellnessRange {
	return { key, label, low, high, tone };
}

/** The caption of the load balance: Garmin's focus phrase of the latest day that has one. */
function loadFocusCaption(days: readonly DailyWellnessDto[]): string | null {
	const latest = days.filter((day) => day.loadBalanceFeedback !== null).reduce<DailyWellnessDto | null>((best, day) => (best === null || day.date > best.date ? day : best), null);
	return latest?.loadBalanceFeedback == null ? null : `Load focus, ${formatLocalDay(latest.date)}: ${loadBalanceFeedbackLabel(latest.loadBalanceFeedback)}`;
}

/** The median of the readings of a column, `null` without any. */
function median(days: readonly DailyWellnessDto[], key: WellnessKey): number | null {
	const values = days
		.map((day) => day[key])
		.filter((value): value is number => typeof value === "number")
		.sort((a, b) => a - b);
	if (values.length === 0) {
		return null;
	}

	const middle = Math.floor(values.length / 2);
	return values.length % 2 === 1 ? values[middle] : (values[middle - 1] + values[middle]) / 2;
}

function basalNote(days: readonly DailyWellnessDto[]): string | null {
	const value = median(days, "bmrKcal");
	return value === null ? null : `Basal median ${formatGrouped(value, 0)} kcal`;
}

/** The calendar-day mean of `source` over the 7 days ending on each day (`trailingMean: 7`), on a key of its own. */
function trailingLine(key: string, source: WellnessKey, label: string, color: ChartSeries["color"], days: number): WellnessSeries {
	return { key, source, label, color, kind: "line", trailingMean: days };
}

/** The calendar-day peak of `source` over the 7 days ending on each day (`trailingMax: 7`), on a key of its own. */
function trailingPeakLine(key: string, source: WellnessKey, label: string, color: ChartSeries["color"], days: number): WellnessSeries {
	return { key, source, label, color, kind: "line", trailingMax: days };
}

function bar(source: WellnessKey, label: string, color: ChartSeries["color"]): WellnessSeries {
	return { key: source, source, label, color, kind: "bar" };
}

const SECONDS_PER_HOUR = 3600;

/** The chart and table families of `GET /api/wellness` (API.md, family table), one unit per chart and no dual axes. */
export const wellnessFamilies: readonly WellnessFamily[] = [
	{
		id: "vo2",
		label: "VO2 and ACWR",
		charts: [{ title: "Acute:chronic workload ratio", unit: "ratio", series: [line("acwr", "ACWR", 3)], references: () => [{ kind: "band", from: 0.8, to: 1.5, label: "Optimal", tone: "good" }] }],
		columns: [
			{ key: "vo2Max", header: "VO2 max", unit: "ml/kg/min", format: decimal },
			{ key: "fitnessAge", header: "Fitness age", unit: "years", format: whole },
			{ key: "acwr", header: "ACWR", unit: "ratio", format: two },
			{ key: "trainingStatus", header: "Status", format: num(trainingStatusLabel), text: true, tone: toneOfCode(trainingStatusTone) },
			{ key: "fitnessTrend", header: "Trend", format: num(fitnessTrendLabel), text: true, tone: toneOfCode(fitnessTrendTone) },
		],
	},
	{
		id: "load",
		label: "Load balance",
		charts: [
			...loadCategories.map((c) => ({ title: c.label, unit: "load", series: [line(c.value, c.label, c.color)], ranges: [range("target", "Target range", c.min, c.max, "good")] })),
			{ title: "Acute load", unit: "load", series: [dottedLine("acuteLoad", "Acute load", 1)], ranges: [range("optimal", "Optimal range", "acuteLoadOptimalMin", "acuteLoadOptimalMax", "good")] },
		],
		caption: loadFocusCaption,
		columns: [
			...loadCategories.map((c) => ({ key: c.value, header: c.short, unit: "load", format: decimal })),
			{ key: "loadBalanceFeedback", header: "Focus", format: text(loadBalanceFeedbackLabel), text: true },
			{ key: "acuteLoad", header: "Acute", unit: "load", format: decimal },
			{ key: "chronicLoad", header: "Chronic", unit: "load", format: decimal },
			{ key: "acwrStatus", header: "ACWR", format: text(acwrStatusLabel), text: true, tone: (value) => acwrStatusTone(String(value)) },
		],
	},
	{
		id: "recovery",
		label: "HRV and recovery",
		charts: [
			{
				title: "Heart rate variability",
				unit: "ms",
				wide: true,
				series: [
					statusPoint("hrvLastNightMs", "Overnight HRV", 2, { source: "hrvStatus", tone: hrvStatusTone, label: hrvStatusLabel }),
					line("hrv7dAvgMs", "7-day average", 4),
					dashedLine("hrvBaselineLowUpperMs", "Low threshold", 3),
				],
				ranges: [range("balanced", "Balanced range", "hrvBaselineBalancedLowMs", "hrvBaselineBalancedUpperMs", "neutral")],
			},
			{ title: "Resting heart rate", unit: "bpm", series: [line("restingHrBpm", "Resting HR", 1)] },
			{ title: "Readiness", unit: "score", series: [line("readinessScore", "Readiness", 3)] },
			{ title: "Body battery", unit: "points", series: [line("bodyBatteryCharged", "Charged", 2), line("bodyBatteryDrained", "Drained", 3)] },
		],
		columns: [
			{ key: "hrvLastNightMs", header: "HRV", unit: "ms", format: decimal },
			{ key: "hrv7dAvgMs", header: "7d avg", unit: "ms", format: decimal },
			{ key: "hrvStatus", header: "HRV status", format: hrvStatus, text: true, tone: (value) => hrvStatusTone(String(value)) },
			{ key: "readinessScore", header: "Readiness", unit: "score", format: whole },
			{ key: "recoveryTimeH", header: "Recovery", unit: "h", format: decimal },
			{ key: "restingHrBpm", header: "RHR", unit: "bpm", format: whole },
			{ key: "bodyBatteryCharged", header: "Batt +", unit: "points", format: whole },
			{ key: "bodyBatteryDrained", header: "Batt −", unit: "points", format: whole },
		],
	},
	{
		id: "sleep",
		label: "Sleep",
		charts: [
			{
				title: "Sleep duration",
				unit: "h",
				series: [line("sleepS", "Sleep", 2, SECONDS_PER_HOUR)],
				references: ({ shortSleepHours }) => (shortSleepHours === null ? [] : [{ kind: "line", value: shortSleepHours, label: "Short sleep" }]),
			},
			{ title: "Sleep score", unit: "score", series: [line("sleepScore", "Sleep score", 1)] },
			{ title: "Sleep stages", unit: "%", series: [line("sleepDeepPercent", "Deep", 4), line("sleepRemPercent", "REM", 3)] },
		],
		columns: [
			{ key: "sleepScore", header: "Score", unit: "score", format: whole },
			{ key: "sleepS", header: "Sleep", unit: "h m", format: duration },
			{ key: "sleepDeepPercent", header: "Deep", unit: "%", format: decimal },
			{ key: "sleepRemPercent", header: "REM", unit: "%", format: decimal },
			{ key: "sleepStressAvg", header: "Stress", unit: "score", format: decimal },
		],
	},
	{
		id: "vitals",
		label: "Vitals",
		charts: [
			{ title: "Blood pressure", unit: "mmHg", series: [line("bpSystolic", "Systolic", 1), line("bpDiastolic", "Diastolic", 2)] },
			{ title: "Maximum heart rate", unit: "bpm", series: [mutedPoint("maxHrBpm", "Max HR", 5), trailingPeakLine("maxHrPeak7", "maxHrBpm", "7-day peak", 5, 7)], completeDaysOnly: true, headlineAvgDecimals: 0 },
			{ title: "Blood oxygen", unit: "%", series: [line("spo2AvgPercent", "Average", 1), line("spo2LowestPercent", "Lowest", 5), line("spo2SleepAvgPercent", "Sleep average", 4)] },
			{ title: "Respiration", unit: "brpm", series: [line("respirationWakingAvg", "Waking", 3), line("respirationSleepAvg", "Sleep", 2)] },
			{ title: "Stress", unit: "score", series: [line("stressAvg", "Stress", 6)] },
		],
		columns: [
			{ key: "bpSystolic", header: "Sys", unit: "mmHg", format: whole },
			{ key: "bpDiastolic", header: "Dia", unit: "mmHg", format: whole },
			{ key: "maxHrBpm", header: "Max HR", unit: "bpm", format: whole },
			{ key: "spo2AvgPercent", header: "SpO2 avg", unit: "%", format: decimal },
			{ key: "spo2LowestPercent", header: "SpO2 low", unit: "%", format: decimal },
			{ key: "spo2SleepAvgPercent", header: "SpO2 sleep", unit: "%", format: decimal },
			{ key: "respirationWakingAvg", header: "Resp wake", unit: "brpm", format: decimal },
			{ key: "respirationSleepAvg", header: "Resp sleep", unit: "brpm", format: decimal },
			{ key: "stressAvg", header: "Stress", unit: "score", format: decimal },
		],
	},
	{
		id: "acclimation",
		label: "Acclimation",
		charts: [{ title: "Acclimation", unit: "%", series: [bar("heatAcclimationPercent", "Heat", 5), bar("altitudeAcclimationPercent", "Altitude", 1)] }],
		zeroIsEmpty: true,
		columns: [
			{ key: "heatAcclimationPercent", header: "Heat", unit: "%", format: decimal },
			{ key: "altitudeAcclimationPercent", header: "Altitude", unit: "%", format: decimal },
		],
	},
	{
		id: "activity",
		label: "Activity and energy",
		charts: [
			{ title: "Steps", unit: "steps", series: [bar("steps", "Steps", 1), trailingLine("stepsMean7", "steps", "7-day mean", 4, 7)] },
			{ title: "Vigorous minutes", unit: "min", series: [bar("vigorousMinutes", "Vigorous", 2)] },
			{ title: "Energy", unit: "kcal", series: [line("activeKcal", "Active", 5)], note: basalNote },
			{ title: "Fluids", unit: "ml", series: [{ ...line("hydrationMl", "Hydration", 1), hideWhenZero: true }, bar("sweatLossMl", "Sweat loss", 5)] },
		],
		columns: [
			{ key: "steps", header: "Steps", unit: "steps", format: grouped },
			{ key: "vigorousMinutes", header: "Vigorous", unit: "min", format: whole },
			{ key: "activeKcal", header: "Active", unit: "kcal", format: grouped },
			{ key: "bmrKcal", header: "Basal", unit: "kcal", format: grouped },
			{ key: "hydrationMl", header: "Hydration", unit: "ml", format: grouped },
			{ key: "sweatLossMl", header: "Sweat", unit: "ml", format: grouped },
		],
	},
];

/** The family for a URL value; an unknown or missing one is the first (VO2 and ACWR). */
export function familyFor(id: string | null): WellnessFamily {
	return wellnessFamilies.find((family) => family.id === id) ?? wellnessFamilies[0];
}

/** The `metrics=` keys a family needs: its table columns, then every chart series, range end and status source not yet listed, in chart order. */
export function metricsOf(family: WellnessFamily): WellnessKey[] {
	const charted = family.charts.flatMap((chart) => [...chart.series.flatMap((s) => (s.status === undefined ? [s.source] : [s.source, s.status.source])), ...(chart.ranges ?? []).flatMap((r) => [r.low, r.high])]);
	return [...new Set([...family.columns.map((column) => column.key), ...charted])];
}
