import type { DailyWellnessDto } from "../api/types";
import type { ChartSeries } from "../components/charts/types";
import { fitnessTrendLabel, fitnessTrendTone, hrvStatusLabel, hrvStatusTone, trainingStatusLabel, trainingStatusTone, type Tone } from "../format/labels";
import { formatDecimal, formatGrouped, formatWhole } from "../format/number";
import { formatDurationHm } from "../format/time";

/** A `daily_wellness` column of the API: every key of the day row but `date`, which is always returned. */
export type WellnessKey = Exclude<keyof DailyWellnessDto, "date">;

/** A chart series read from one column; `divisor` converts the stored unit to the chart's (`sleepS` seconds to hours). */
export interface WellnessSeries extends ChartSeries {
	readonly source: WellnessKey;
	readonly divisor?: number;
}

export interface WellnessChartSpec {
	readonly title: string;
	/** The one unit of the y axis; every series is in it. */
	readonly unit: string;
	readonly series: readonly WellnessSeries[];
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
}

function num(format: (value: number) => string): (value: number | string) => string {
	return (value) => (typeof value === "number" ? format(value) : value);
}

const decimal = num((v) => formatDecimal(v));
const two = num((v) => formatDecimal(v, 2));
const whole = num(formatWhole);
const grouped = num((v) => formatGrouped(v, 0));
const duration = num(formatDurationHm);
const hrvStatus = (value: number | string) => hrvStatusLabel(String(value));

function toneOfCode(tone: (code: number) => Tone): (value: number | string) => Tone {
	return (value) => (typeof value === "number" ? tone(value) : "neutral");
}

function line(source: WellnessKey, label: string, color: ChartSeries["color"], divisor?: number): WellnessSeries {
	return { key: source, source, label, color, kind: "line", divisor };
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
		charts: [{ title: "Training load", unit: "load", series: [line("loadAerobicLow", "Aerobic low", 1), line("loadAerobicHigh", "Aerobic high", 2), line("loadAnaerobic", "Anaerobic", 3)] }],
		columns: [
			{ key: "loadAerobicLow", header: "Aerobic low (load)", format: decimal },
			{ key: "loadAerobicHigh", header: "Aerobic high (load)", format: decimal },
			{ key: "loadAnaerobic", header: "Anaerobic (load)", format: decimal },
		],
	},
	{
		id: "recovery",
		label: "HRV and recovery",
		charts: [
			{ title: "Heart rate variability", unit: "ms", series: [line("hrvLastNightMs", "Overnight HRV", 2), line("hrv7dAvgMs", "7-day average", 4)] },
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

/** The `metrics=` keys a family needs: its table columns. */
export function metricsOf(family: WellnessFamily): WellnessKey[] {
	return family.columns.map((column) => column.key);
}
