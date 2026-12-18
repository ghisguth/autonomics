import type { RunClassificationSettings, TargetSettings, ThrottleSettings } from "../api/types";

/** `int`: a whole number the C# model stores as an integer (step 1); `decimal`: any number (step any). */
export type FieldKind = "int" | "decimal";

/** The throttle keys that hold a number. */
export type NumericThrottleKey = { [K in keyof ThrottleSettings]: ThrottleSettings[K] extends number ? K : never }[keyof ThrottleSettings];

/** The throttle keys whose wire value may be null (hrvIntervalsFloorMs); an empty input sends null. */
export type OptionalThrottleKey = { [K in keyof ThrottleSettings]: null extends ThrottleSettings[K] ? K : never }[keyof ThrottleSettings];

export interface ThrottleField {
	readonly key: NumericThrottleKey | OptionalThrottleKey;
	readonly label: string;
	readonly kind: FieldKind;
	/** A muted line under the label, linked to the input as its description. */
	readonly help?: string;
	/** An empty input sends null instead of an error; only the nullable wire keys may be optional. */
	readonly optional?: true;
}

export interface TargetField {
	readonly key: "weightMinKg" | "weightMaxKg" | "leanMassFloorKg";
	readonly label: string;
}

export interface WeeklyTemplateField {
	readonly key: "plannedQualityRunsPerWeek" | "plannedLongRunsPerWeek" | "plannedStrengthSessionsMin" | "plannedStrengthSessionsPerWeek";
	readonly label: string;
	readonly help: string;
}

/** The weekly template: the planned counts behind the strength compliance and the weekly rollup's template column; 0 switches a slot off. */
export const weeklyTemplateFields: readonly WeeklyTemplateField[] = [
	{ key: "plannedQualityRunsPerWeek", label: "Planned quality runs /wk", help: "Threshold or interval runs planned per week; 0 to 7, and 0 switches the slot off" },
	{ key: "plannedLongRunsPerWeek", label: "Planned long runs /wk", help: "Compliant long runs planned per week; 0 to 7, and 0 switches the slot off" },
	{ key: "plannedStrengthSessionsMin", label: "Strength minimum /wk", help: "Strength sessions per week that meets the template; 0 to 7, and 0 switches the slot off" },
	{ key: "plannedStrengthSessionsPerWeek", label: "Planned strength sessions /wk", help: "Strength sessions planned per week, at least the minimum; 0 to 7" },
];

export interface ThrottleGroup {
	readonly title: string;
	readonly fields: readonly ThrottleField[];
}

/** The throttle form, by group. Ranges are the server's to judge; the form only checks that a field is a number. */
export const throttleGroups: readonly ThrottleGroup[] = [
	{
		title: "General",
		fields: [
			{ key: "minimumSignals", label: "Signals needed for a verdict", kind: "int" },
			{ key: "baselineDays", label: "Baseline window (days)", kind: "int" },
			{ key: "baselineGapDays", label: "Baseline gap (days)", kind: "int", help: "Recent days the baseline leaves out, so a long dip cannot pull its own baseline down; 0 includes them" },
			{ key: "minimumBaselineDays", label: "Minimum baseline days", kind: "int" },
		],
	},
	{
		title: "HRV",
		fields: [
			{ key: "hrvAverageDays", label: "HRV average (days)", kind: "int" },
			{ key: "hrvSdMultiplier", label: "HRV threshold (SD below baseline)", kind: "decimal" },
			{ key: "hrvStatusDays", label: "HRV status window (days)", kind: "int" },
			{ key: "hrvStatusMinimumDays", label: "Bad HRV status days", kind: "int", help: "Days in the status window with HRV status LOW, UNBALANCED or POOR that fire the signal" },
		],
	},
	{
		title: "Sleep",
		fields: [
			{ key: "sleepAverageDays", label: "Sleep average (days)", kind: "int" },
			{ key: "sleepFloorPercentile", label: "Sleep floor percentile", kind: "decimal" },
		],
	},
	{
		title: "Readiness",
		fields: [
			{ key: "readinessAverageDays", label: "Readiness average (days)", kind: "int" },
			{ key: "readinessFloorPercentile", label: "Readiness floor percentile", kind: "decimal" },
		],
	},
	{
		title: "Short sleep",
		fields: [
			{ key: "shortSleepHours", label: "Short night under (hours)", kind: "decimal" },
			{ key: "shortSleepNights", label: "Short-sleep window (nights)", kind: "int" },
		],
	},
	{
		title: "HRV falling & intervals",
		fields: [
			{ key: "hrvFallingDays", label: "HRV falling window (days)", kind: "int", help: "Days between the two HRV averages the falling rule compares; 1 to 30" },
			{ key: "hrvFallingSdMultiplier", label: "HRV falling drop (SD below baseline)", kind: "decimal", help: "How far the recent average must fall over that window to hold intervals; 0 to 5" },
			{ key: "hrvIntervalsFloorMs", label: "HRV interval floor (ms)", kind: "decimal", optional: true, help: "Hold intervals while the HRV average is strictly below this; leave empty to keep intervals cleared" },
		],
	},
];

export const targetFields: readonly TargetField[] = [
	{ key: "weightMinKg", label: "Weight band low (kg)" },
	{ key: "weightMaxKg", label: "Weight band high (kg)" },
	{ key: "leanMassFloorKg", label: "Lean mass floor (kg)" },
];

export interface CadenceLockField {
	readonly key: keyof Pick<RunClassificationSettings, "cadenceLockHrBpm" | "cadenceLockPaceSPerKm">;
	readonly label: string;
	readonly help: string;
}

/** The cadence-lock thresholds: outdoor running samples above the heart rate and slower than the pace are held out of the HR zones and the decoupling (ANALYTICS.md §4). */
export const cadenceLockFields: readonly CadenceLockField[] = [
	{ key: "cadenceLockHrBpm", label: "Cadence-lock heart rate (bpm)", help: "Outdoor samples above this heart rate at a slow pace are held out of the HR zones and the decoupling; 100 to 250" },
	{ key: "cadenceLockPaceSPerKm", label: "Cadence-lock pace (s/km)", help: "Outdoor samples slower than this pace count as cadence lock; 180 to 900, and 390 is 6:30/km" },
];

export interface Z2ComplianceField {
	readonly key: keyof Pick<RunClassificationSettings, "z2MaxAvgHrBpm" | "z2MaxZ4Min">;
	readonly label: string;
	readonly kind: FieldKind;
	readonly help: string;
}

/** The planned-Z2 ceilings: a long Z2 run over either is flagged and leaves the long-run comparison (ANALYTICS.md §5). */
export const z2ComplianceFields: readonly Z2ComplianceField[] = [
	{ key: "z2MaxAvgHrBpm", label: "Planned Z2 heart rate ceiling (bpm)", kind: "int", help: "Long Z2 runs averaging above this heart rate are flagged and leave the long-run comparison; 80 to 220" },
	{ key: "z2MaxZ4Min", label: "Planned Z2 Z4 limit (min)", kind: "decimal", help: "Long Z2 runs with more Z4 time than this are flagged and leave the long-run comparison; 0 to 120, and 0 allows none" },
];

/** The form's field id, which is also the server's error key: `throttle.baselineDays`, `targets.weightMinKg`. */
export const throttlePath = (key: keyof ThrottleSettings) => `throttle.${key}`;
export const targetPath = (key: keyof TargetSettings) => `targets.${key}`;
export const cadenceLockPath = (key: CadenceLockField["key"]) => `runClassification.${key}`;
export const z2Path = (key: Z2ComplianceField["key"]) => `runClassification.${key}`;

export const EXCLUDED_TAGS_ID = throttlePath("baselineExcludedTags");
