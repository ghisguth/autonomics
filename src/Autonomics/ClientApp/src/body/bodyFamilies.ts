import type { BodyMeasurementDto, FitIndexKind } from "../api/types";
import type { ChartSeries } from "../components/charts/types";
import { formatDecimal, formatWhole } from "../format/number";

/** A numeric value column of a body reading. */
export type BodyKey = Exclude<keyof BodyMeasurementDto, "kind" | "measuredLocal" | "seq" | "date">;

export interface BodySeries extends ChartSeries {
	readonly source: BodyKey;
}

export interface BodyChartSpec {
	readonly title: string;
	/** The one unit of the y axis; every series is in it. */
	readonly unit: string;
	readonly series: readonly BodySeries[];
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

function line(source: BodyKey, label: string, color: ChartSeries["color"]): BodySeries {
	return { key: source, source, label, color, kind: "line" };
}

/** The scale and tape tabs; Weight, Composition and the tape charts plot every reading of the kind, the rest is table-only. */
export const bodyFamilies: readonly BodyFamily[] = [
	{
		id: "scale",
		label: "Scale",
		kind: "scale",
		charts: [
			{ title: "Weight", unit: "kg", series: [line("weightKg", "Weight", 1), line("muscleMassKg", "Muscle mass", 2), line("fatFreeKg", "Fat-free mass", 4)] },
			{ title: "Composition", unit: "%", series: [line("bodyFatPercent", "Body fat", 5), line("skeletalMusclePercent", "Skeletal muscle", 2), line("bodyWaterPercent", "Body water", 1)] },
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
			{
				title: "Torso",
				unit: "cm",
				series: [line("neckCm", "Neck", 1), line("shoulderCm", "Shoulder", 2), line("chestCm", "Chest", 3), line("waistCm", "Waist", 4), line("abdomenCm", "Abdomen", 5), line("hipCm", "Hip", 6)],
			},
			{
				title: "Limbs",
				unit: "cm",
				series: [
					line("bicepsLeftCm", "Biceps left", 1),
					line("bicepsRightCm", "Biceps right", 2),
					line("thighLeftCm", "Thigh left", 3),
					line("thighRightCm", "Thigh right", 4),
					line("calfLeftCm", "Calf left", 5),
					line("calfRightCm", "Calf right", 6),
				],
			},
			{ title: "Waist-hip ratio", unit: "ratio", series: [line("waistHipRatio", "Waist-hip ratio", 3)] },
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
