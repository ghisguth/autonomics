import type { DailyWellnessDto } from "../api/types";
import type { ChartRange, ChartSeries } from "../components/charts/types";
import { acwrStatusLabel, acwrStatusTone, fitnessTrendLabel, fitnessTrendTone, hrvStatusLabel, hrvStatusTone, loadBalanceFeedbackLabel, trainingStatusLabel, trainingStatusTone, type Tone } from "../format/labels";
import { formatDecimal, formatGrouped, formatWhole } from "../format/number";
import { formatDurationHm, formatLocalDay } from "../format/time";

/** A `daily_wellness` column of the API: every key of the day row but `date`, which is always returned. */
export type WellnessKey = Exclude<keyof DailyWellnessDto, "date">;

/** A chart series read from one column; `divisor` converts the stored unit to the chart's (`sleepS` seconds to hours). */
export interface WellnessSeries extends ChartSeries {
	readonly source: WellnessKey;
	readonly divisor?: number;
	/** Colours each point by a text column of its day (`hrvStatus`); the tone and the label are read from that text. */
	readonly status?: { readonly source: WellnessKey; readonly tone: (value: string) => Tone; readonly label: (value: string) => string };
}

/** A per-day band between two columns, stored as Garmin delivers them; `key` is the band's own row key. */
export interface WellnessRange extends ChartRange {
	readonly low: WellnessKey;
	readonly high: WellnessKey;
}

export interface WellnessChartSpec {
	readonly title: string;
	/** The one unit of the y axis; every series is in it. */
	readonly unit: string;
	readonly series: readonly WellnessSeries[];
	readonly ranges?: readonly WellnessRange[];
}

export interface WellnessColumn {
	readonly key: WellnessKey;
	/** The header text with its unit in brackets. */
	readonly header: string;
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

function bar(source: WellnessKey, label: string, color: ChartSeries["color"]): WellnessSeries {
	return { key: source, source, label, color, kind: "bar" };
}

const SECONDS_PER_HOUR = 3600;

/** The chart and table families of `GET /api/wellness` (API.md, family table), one unit per chart and no dual axes. */
export const wellnessFamilies: readonly WellnessFamily[] = [
	{
		id: "vo2",
		label: "VO2 and ACWR",
		charts: [{ title: "Acute:chronic workload ratio", unit: "ratio", series: [line("acwr", "ACWR", 3)] }],
		columns: [
			{ key: "vo2Max", header: "VO2 max (ml/kg/min)", format: decimal },
			{ key: "fitnessAge", header: "Fitness age (years)", format: whole },
			{ key: "acwr", header: "ACWR (ratio)", format: two },
			{ key: "trainingStatus", header: "Training status", format: num(trainingStatusLabel), text: true, tone: toneOfCode(trainingStatusTone) },
			{ key: "fitnessTrend", header: "Fitness trend", format: num(fitnessTrendLabel), text: true, tone: toneOfCode(fitnessTrendTone) },
		],
	},
	{
		id: "load",
		label: "Load balance",
		charts: [
			{ title: "Aerobic low", unit: "load", series: [line("loadAerobicLow", "Aerobic low", 1)], ranges: [range("target", "Target range", "loadAerobicLowTargetMin", "loadAerobicLowTargetMax", "good")] },
			{ title: "Aerobic high", unit: "load", series: [line("loadAerobicHigh", "Aerobic high", 2)], ranges: [range("target", "Target range", "loadAerobicHighTargetMin", "loadAerobicHighTargetMax", "good")] },
			{ title: "Anaerobic", unit: "load", series: [line("loadAnaerobic", "Anaerobic", 3)], ranges: [range("target", "Target range", "loadAnaerobicTargetMin", "loadAnaerobicTargetMax", "good")] },
			{ title: "Acute load", unit: "load", series: [dottedLine("acuteLoad", "Acute load", 1)], ranges: [range("optimal", "Optimal range", "acuteLoadOptimalMin", "acuteLoadOptimalMax", "good")] },
		],
		caption: loadFocusCaption,
		columns: [
			{ key: "loadAerobicLow", header: "Aerobic low (load)", format: decimal },
			{ key: "loadAerobicHigh", header: "Aerobic high (load)", format: decimal },
			{ key: "loadAnaerobic", header: "Anaerobic (load)", format: decimal },
			{ key: "loadBalanceFeedback", header: "Load focus", format: text(loadBalanceFeedbackLabel), text: true },
			{ key: "acuteLoad", header: "Acute load (load)", format: decimal },
			{ key: "chronicLoad", header: "Chronic load (load)", format: decimal },
			{ key: "acwrStatus", header: "ACWR status", format: text(acwrStatusLabel), text: true, tone: (value) => acwrStatusTone(String(value)) },
		],
	},
	{
		id: "recovery",
		label: "HRV and recovery",
		charts: [
			{
				title: "Heart rate variability",
				unit: "ms",
				series: [
					statusPoint("hrvLastNightMs", "Overnight HRV", 2, { source: "hrvStatus", tone: hrvStatusTone, label: hrvStatusLabel }),
					line("hrv7dAvgMs", "7-day average", 4),
					dashedLine("hrvBaselineLowUpperMs", "Low threshold", 3),
				],
				ranges: [range("balanced", "Balanced range", "hrvBaselineBalancedLowMs", "hrvBaselineBalancedUpperMs", "neutral")],
			},
			{ title: "Resting heart rate", unit: "bpm", series: [line("restingHrBpm", "Resting HR", 1)] },
			{ title: "Readiness", unit: "score", series: [line("readinessScore", "Readiness", 3)] },
			{ title: "Body battery", unit: "points", series: [line("bodyBatteryCharged", "Charged", 2), line("bodyBatteryDrained", "Drained", 5)] },
		],
		columns: [
			{ key: "hrvLastNightMs", header: "HRV (ms)", format: decimal },
			{ key: "hrv7dAvgMs", header: "HRV 7-day (ms)", format: decimal },
			{ key: "hrvStatus", header: "HRV status", format: hrvStatus, text: true, tone: (value) => hrvStatusTone(String(value)) },
			{ key: "readinessScore", header: "Readiness (score)", format: whole },
			{ key: "recoveryTimeH", header: "Recovery time (h)", format: decimal },
			{ key: "restingHrBpm", header: "Resting HR (bpm)", format: whole },
			{ key: "bodyBatteryCharged", header: "Battery charged (points)", format: whole },
			{ key: "bodyBatteryDrained", header: "Battery drained (points)", format: whole },
		],
	},
	{
		id: "sleep",
		label: "Sleep",
		charts: [
			{ title: "Sleep duration", unit: "h", series: [line("sleepS", "Sleep", 2, SECONDS_PER_HOUR)] },
			{ title: "Sleep score", unit: "score", series: [line("sleepScore", "Sleep score", 1)] },
			{ title: "Sleep stages", unit: "%", series: [line("sleepDeepPercent", "Deep", 4), line("sleepRemPercent", "REM", 3)] },
		],
		columns: [
			{ key: "sleepScore", header: "Sleep score (score)", format: whole },
			{ key: "sleepS", header: "Sleep (h m)", format: duration },
			{ key: "sleepDeepPercent", header: "Deep (%)", format: decimal },
			{ key: "sleepRemPercent", header: "REM (%)", format: decimal },
			{ key: "sleepStressAvg", header: "Sleep stress (score)", format: decimal },
		],
	},
	{
		id: "vitals",
		label: "Vitals",
		charts: [
			{ title: "Blood pressure", unit: "mmHg", series: [line("bpSystolic", "Systolic", 1), line("bpDiastolic", "Diastolic", 2)] },
			{ title: "Maximum heart rate", unit: "bpm", series: [line("maxHrBpm", "Max HR", 5)] },
			{ title: "Blood oxygen", unit: "%", series: [line("spo2AvgPercent", "Average", 1), line("spo2LowestPercent", "Lowest", 5), line("spo2SleepAvgPercent", "Sleep average", 4)] },
			{ title: "Respiration", unit: "brpm", series: [line("respirationWakingAvg", "Waking", 3), line("respirationSleepAvg", "Sleep", 2)] },
			{ title: "Stress", unit: "score", series: [line("stressAvg", "Stress", 6)] },
		],
		columns: [
			{ key: "bpSystolic", header: "Systolic (mmHg)", format: whole },
			{ key: "bpDiastolic", header: "Diastolic (mmHg)", format: whole },
			{ key: "maxHrBpm", header: "Max HR (bpm)", format: whole },
			{ key: "spo2AvgPercent", header: "SpO2 avg (%)", format: decimal },
			{ key: "spo2LowestPercent", header: "SpO2 lowest (%)", format: decimal },
			{ key: "spo2SleepAvgPercent", header: "SpO2 sleep (%)", format: decimal },
			{ key: "respirationWakingAvg", header: "Respiration waking (brpm)", format: decimal },
			{ key: "respirationSleepAvg", header: "Respiration sleep (brpm)", format: decimal },
			{ key: "stressAvg", header: "Stress (score)", format: decimal },
		],
	},
	{
		id: "acclimation",
		label: "Acclimation",
		charts: [{ title: "Acclimation", unit: "%", series: [line("heatAcclimationPercent", "Heat", 5), line("altitudeAcclimationPercent", "Altitude", 1)] }],
		columns: [
			{ key: "heatAcclimationPercent", header: "Heat (%)", format: decimal },
			{ key: "altitudeAcclimationPercent", header: "Altitude (%)", format: decimal },
		],
	},
	{
		id: "activity",
		label: "Activity and energy",
		charts: [
			{ title: "Steps", unit: "steps", series: [bar("steps", "Steps", 1)] },
			{ title: "Vigorous minutes", unit: "min", series: [bar("vigorousMinutes", "Vigorous", 2)] },
			{ title: "Energy", unit: "kcal", series: [line("activeKcal", "Active", 5), line("bmrKcal", "Basal", 4)] },
			{ title: "Fluids", unit: "ml", series: [line("hydrationMl", "Hydration", 1), line("sweatLossMl", "Sweat loss", 5)] },
		],
		columns: [
			{ key: "steps", header: "Steps (steps)", format: grouped },
			{ key: "vigorousMinutes", header: "Vigorous (min)", format: whole },
			{ key: "activeKcal", header: "Active energy (kcal)", format: grouped },
			{ key: "bmrKcal", header: "Basal energy (kcal)", format: grouped },
			{ key: "hydrationMl", header: "Hydration (ml)", format: grouped },
			{ key: "sweatLossMl", header: "Sweat loss (ml)", format: grouped },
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
