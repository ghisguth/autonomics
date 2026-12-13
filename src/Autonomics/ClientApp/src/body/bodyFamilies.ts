import type { BodyMeasurementDto, FitIndexKind } from "../api/types";
import type { ChartReference, ChartSeries } from "../components/charts/types";
import { formatDecimal, formatWhole } from "../format/number";

/** A numeric value column of a body reading. */
export type BodyKey = Exclude<keyof BodyMeasurementDto, "kind" | "measuredLocal" | "seq" | "date">;

export interface BodySeries extends ChartSeries {
	/** The value of a reading in this series; `null` where the reading has none. */
	readonly value: (row: BodyMeasurementDto) => number | null;
}

export interface BodyChartSpec {
	readonly title: string;
	/** The one unit of the y axis; every series is in it. */
	readonly unit: string;
	readonly series: readonly BodySeries[];
	/** A small chart for one metric, fitted to its own axis. */
	readonly compact?: boolean;
	/** The Settings targets this chart draws; only the two scale charts have one. */
	readonly references?: (targets: BodyTargets) => readonly ChartReference[];
}

/** The weight band and the lean-mass floor saved in Settings; `null` is a target not set or not known (loading, failed). */
export interface BodyTargets {
	readonly weightMinKg: number | null;
	readonly weightMaxKg: number | null;
	readonly leanMassFloorKg: number | null;
}

export const noTargets: BodyTargets = { weightMinKg: null, weightMaxKg: null, leanMassFloorKg: null };

export interface BodyColumn {
	readonly key: BodyKey;
	/** The short header text, `Weight`; the unit is not in it. */
	readonly header: string;
	/** The unit, a muted second header line (`kg`, `ratio`). */
	readonly unit: string;
	readonly format: (value: number) => string;
}

export interface BodyFamily {
	readonly id: string;
	readonly label: string;
	/** The readings of this kind belong to the tab. */
	readonly kind: FitIndexKind;
	readonly charts: readonly BodyChartSpec[];
	readonly columns: readonly BodyColumn[];
}

const one = (value: number) => formatDecimal(value);
const two = (value: number) => formatDecimal(value, 2);

/** Display only: the two values of one reading (the scale computes fat-free mass from weight and body fat), rounded to 0.01; `null` when either is missing or the difference is negative. */
export function fatMassKg(row: BodyMeasurementDto): number | null {
	if (row.weightKg === null || row.fatFreeKg === null) {
		return null;
	}

	const fat = Math.round((row.weightKg - row.fatFreeKg) * 100) / 100;
	return fat < 0 ? null : fat;
}

/** A measured reading joined to the next by a thin line with a dot on each reading. */
function reading(source: BodyKey, label: string, color: ChartSeries["color"], value: BodySeries["value"] = (row) => row[source]): BodySeries {
	return { key: source, label, color, kind: "line", connect: true, dots: true, thin: true, value };
}

/** One tape site: a chart and a row of the change table; a limb has two sides on one axis. */
export interface TapeSite {
	readonly title: string;
	readonly unit: string;
	/** One key, or the left and the right side. */
	readonly keys: readonly BodyKey[];
	/** The side labels of a pair; a single site is labelled with its title. */
	readonly labels: readonly string[];
	readonly colors: readonly ChartSeries["color"][];
	/** Decimals of the values in the change table. */
	readonly digits: number;
}

const site = (title: string, key: BodyKey, color: ChartSeries["color"], unit = "cm", digits = 1): TapeSite => ({ title, unit, keys: [key], labels: [title], colors: [color], digits });
const limb = (title: string, left: BodyKey, right: BodyKey): TapeSite => ({ title, unit: "cm", keys: [left, right], labels: ["Left", "Right"], colors: [1, 2], digits: 1 });

/** The one list the tape charts and the change table are built from, in display order. */
export const tapeSites: readonly TapeSite[] = [
	site("Neck", "neckCm", 1),
	site("Shoulder", "shoulderCm", 2),
	site("Chest", "chestCm", 3),
	site("Waist", "waistCm", 4),
	site("Abdomen", "abdomenCm", 5),
	site("Hip", "hipCm", 6),
	limb("Biceps", "bicepsLeftCm", "bicepsRightCm"),
	limb("Thigh", "thighLeftCm", "thighRightCm"),
	limb("Calf", "calfLeftCm", "calfRightCm"),
	site("Waist-hip ratio", "waistHipRatio", 3, "ratio", 2),
];

function tapeChart(tape: TapeSite): BodyChartSpec {
	return { title: tape.title, unit: tape.unit, compact: true, series: tape.keys.map((key, index) => reading(key, tape.labels[index], tape.colors[index])) };
}

/** One small chart for one metric. */
function single(title: string, unit: string, source: BodyKey, color: ChartSeries["color"]): BodyChartSpec {
	return { title, unit, compact: true, series: [reading(source, title, color)] };
}

const trend: BodySeries = { key: "weightTrendKg", label: "Trend", color: 4, kind: "line", connect: true, value: (row) => row.weightTrendKg };

/** The saved weight band on the Weight chart: a shaded band between two different bounds, a dashed line for one bound or for both at the same value. */
export function weightBand(targets: BodyTargets): readonly ChartReference[] {
	const { weightMinKg: min, weightMaxKg: max } = targets;
	if (min !== null && max !== null) {
		return min === max ? [{ kind: "line", value: min, label: "Weight band" }] : [{ kind: "band", from: Math.min(min, max), to: Math.max(min, max), label: "Weight band", tone: "good" }];
	}

	if (min !== null) {
		return [{ kind: "line", value: min, label: "Weight band low" }];
	}

	if (max !== null) {
		return [{ kind: "line", value: max, label: "Weight band high" }];
	}

	return [];
}

/** The saved lean-mass floor on the Fat-free mass chart, the one chart that plots the lean mass; nothing when it is not set. */
export function leanMassFloor(targets: BodyTargets): readonly ChartReference[] {
	return targets.leanMassFloorKg === null ? [] : [{ kind: "line", value: targets.leanMassFloorKg, label: "Lean mass floor" }];
}

/** The scale and tape tabs; Every chart plots every reading of the kind, the rest is table-only. */
export const bodyFamilies: readonly BodyFamily[] = [
	{
		id: "scale",
		label: "Scale",
		kind: "scale",
		charts: [
			{ title: "Weight", unit: "kg", series: [reading("weightKg", "Weight", 1), trend], references: weightBand },
			{ title: "Fat-free mass", unit: "kg", series: [reading("fatFreeKg", "Fat-free mass", 4)], references: leanMassFloor },
			{ title: "Fat mass", unit: "kg", series: [{ ...reading("fatFreeKg", "Fat mass", 5, fatMassKg), key: "fatMassKg" }] },
			single("Body fat", "%", "bodyFatPercent", 5),
			single("Skeletal muscle", "%", "skeletalMusclePercent", 2),
			single("Body water", "%", "bodyWaterPercent", 1),
		],
		columns: [
			{ key: "weightKg", header: "Weight", unit: "kg", format: one },
			{ key: "bmi", header: "BMI", unit: "kg/m²", format: one },
			{ key: "bodyFatPercent", header: "Body fat", unit: "%", format: one },
			{ key: "fatFreeKg", header: "Fat-free", unit: "kg", format: one },
			{ key: "subcutaneousFatPercent", header: "Subcutaneous fat", unit: "%", format: one },
			{ key: "visceralFat", header: "Visceral fat", unit: "index", format: one },
			{ key: "bodyWaterPercent", header: "Body water", unit: "%", format: one },
			{ key: "skeletalMusclePercent", header: "Skeletal muscle", unit: "%", format: one },
			{ key: "muscleMassKg", header: "Muscle mass", unit: "kg", format: one },
			{ key: "boneMassKg", header: "Bone mass", unit: "kg", format: one },
			{ key: "proteinPercent", header: "Protein", unit: "%", format: one },
			{ key: "bmrKcal", header: "BMR", unit: "kcal", format: formatWhole },
			{ key: "metabolicAge", header: "Metabolic age", unit: "years", format: formatWhole },
		],
	},
	{
		id: "tape",
		label: "Tape",
		kind: "tape",
		charts: tapeSites.map(tapeChart),
		columns: [
			{ key: "neckCm", header: "Neck", unit: "cm", format: one },
			{ key: "shoulderCm", header: "Shoulder", unit: "cm", format: one },
			{ key: "chestCm", header: "Chest", unit: "cm", format: one },
			{ key: "waistCm", header: "Waist", unit: "cm", format: one },
			{ key: "abdomenCm", header: "Abdomen", unit: "cm", format: one },
			{ key: "hipCm", header: "Hip", unit: "cm", format: one },
			{ key: "bicepsLeftCm", header: "Biceps L", unit: "cm", format: one },
			{ key: "bicepsRightCm", header: "Biceps R", unit: "cm", format: one },
			{ key: "thighLeftCm", header: "Thigh L", unit: "cm", format: one },
			{ key: "thighRightCm", header: "Thigh R", unit: "cm", format: one },
			{ key: "calfLeftCm", header: "Calf L", unit: "cm", format: one },
			{ key: "calfRightCm", header: "Calf R", unit: "cm", format: one },
			{ key: "waistHipRatio", header: "Waist-hip", unit: "ratio", format: two },
		],
	},
];

/** The tab for a URL value; an unknown or missing one is the scale. */
export function bodyFamilyFor(id: string | null): BodyFamily {
	return bodyFamilies.find((family) => family.id === id) ?? bodyFamilies[0];
}
