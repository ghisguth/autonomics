import type { BodyMeasurementDto, FitIndexKind } from "../api/types";
import type { ChartSeries } from "../components/charts/types";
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
	/** Plot only the last reading of each day (stacked bars of two readings of one day would overlap). */
	readonly lastOfDay?: boolean;
	/** A small chart for one metric, fitted to its own axis. */
	readonly compact?: boolean;
}

export interface BodyColumn {
	readonly key: BodyKey;
	/** The header text with its unit in brackets. */
	readonly header: string;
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
function reading(source: BodyKey, label: string, color: ChartSeries["color"]): BodySeries {
	return { key: source, label, color, kind: "line", connect: true, dots: true, thin: true, value: (row) => row[source] };
}

/** One small chart for one metric. */
function single(title: string, unit: string, source: BodyKey, color: ChartSeries["color"]): BodyChartSpec {
	return { title, unit, compact: true, series: [reading(source, title, color)] };
}

const trend: BodySeries = { key: "weightTrendKg", label: "Trend", color: 4, kind: "line", connect: true, value: (row) => row.weightTrendKg };

/** The scale and tape tabs; Weight, the metric charts and the tape charts plot every reading of the kind, Mass the last of each day, the rest is table-only. */
export const bodyFamilies: readonly BodyFamily[] = [
	{
		id: "scale",
		label: "Scale",
		kind: "scale",
		charts: [
			{ title: "Weight", unit: "kg", series: [reading("weightKg", "Weight", 1), trend] },
			{
				title: "Mass",
				unit: "kg",
				lastOfDay: true,
				series: [
					{ key: "fatMassKg", label: "Fat mass", color: 5, kind: "bar", stack: "mass", value: fatMassKg },
					{ key: "fatFreeKg", label: "Fat-free mass", color: 4, kind: "bar", stack: "mass", value: (row) => row.fatFreeKg },
				],
			},
			single("Body fat", "%", "bodyFatPercent", 5),
			single("Skeletal muscle", "%", "skeletalMusclePercent", 2),
			single("Body water", "%", "bodyWaterPercent", 1),
		],
		columns: [
			{ key: "weightKg", header: "Weight (kg)", format: one },
			{ key: "bmi", header: "BMI (kg/m²)", format: one },
			{ key: "bodyFatPercent", header: "Body fat (%)", format: one },
			{ key: "fatFreeKg", header: "Fat-free (kg)", format: one },
			{ key: "subcutaneousFatPercent", header: "Subcutaneous fat (%)", format: one },
			{ key: "visceralFat", header: "Visceral fat (index)", format: one },
			{ key: "bodyWaterPercent", header: "Body water (%)", format: one },
			{ key: "skeletalMusclePercent", header: "Skeletal muscle (%)", format: one },
			{ key: "muscleMassKg", header: "Muscle mass (kg)", format: one },
			{ key: "boneMassKg", header: "Bone mass (kg)", format: one },
			{ key: "proteinPercent", header: "Protein (%)", format: one },
			{ key: "bmrKcal", header: "BMR (kcal)", format: formatWhole },
			{ key: "metabolicAge", header: "Metabolic age (years)", format: formatWhole },
		],
	},
	{
		id: "tape",
		label: "Tape",
		kind: "tape",
		charts: [
			single("Neck", "cm", "neckCm", 1),
			single("Shoulder", "cm", "shoulderCm", 2),
			single("Chest", "cm", "chestCm", 3),
			single("Waist", "cm", "waistCm", 4),
			single("Abdomen", "cm", "abdomenCm", 5),
			single("Hip", "cm", "hipCm", 6),
			{ title: "Biceps", unit: "cm", compact: true, series: [reading("bicepsLeftCm", "Left", 1), reading("bicepsRightCm", "Right", 2)] },
			{ title: "Thigh", unit: "cm", compact: true, series: [reading("thighLeftCm", "Left", 1), reading("thighRightCm", "Right", 2)] },
			{ title: "Calf", unit: "cm", compact: true, series: [reading("calfLeftCm", "Left", 1), reading("calfRightCm", "Right", 2)] },
			single("Waist-hip ratio", "ratio", "waistHipRatio", 3),
		],
		columns: [
			{ key: "neckCm", header: "Neck (cm)", format: one },
			{ key: "shoulderCm", header: "Shoulder (cm)", format: one },
			{ key: "chestCm", header: "Chest (cm)", format: one },
			{ key: "waistCm", header: "Waist (cm)", format: one },
			{ key: "abdomenCm", header: "Abdomen (cm)", format: one },
			{ key: "hipCm", header: "Hip (cm)", format: one },
			{ key: "bicepsLeftCm", header: "Biceps left (cm)", format: one },
			{ key: "bicepsRightCm", header: "Biceps right (cm)", format: one },
			{ key: "thighLeftCm", header: "Thigh left (cm)", format: one },
			{ key: "thighRightCm", header: "Thigh right (cm)", format: one },
			{ key: "calfLeftCm", header: "Calf left (cm)", format: one },
			{ key: "calfRightCm", header: "Calf right (cm)", format: one },
			{ key: "waistHipRatio", header: "Waist-hip (ratio)", format: two },
		],
	},
];

/** The tab for a URL value; an unknown or missing one is the scale. */
export function bodyFamilyFor(id: string | null): BodyFamily {
	return bodyFamilies.find((family) => family.id === id) ?? bodyFamilies[0];
}
