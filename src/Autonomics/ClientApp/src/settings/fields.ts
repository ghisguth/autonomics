import type { TargetSettings, ThrottleSettings } from "../api/types";

/** `int`: a whole number the C# model stores as an integer (step 1); `decimal`: any number (step any). */
export type FieldKind = "int" | "decimal";

/** The throttle keys that hold a number. */
export type NumericThrottleKey = { [K in keyof ThrottleSettings]: ThrottleSettings[K] extends number ? K : never }[keyof ThrottleSettings];

export interface ThrottleField {
	readonly key: NumericThrottleKey;
	readonly label: string;
	readonly kind: FieldKind;
	/** A muted line under the label, linked to the input as its description. */
	readonly help?: string;
}

export interface TargetField {
	readonly key: keyof TargetSettings;
	readonly label: string;
}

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
];

export const targetFields: readonly TargetField[] = [
	{ key: "weightMinKg", label: "Weight band low (kg)" },
	{ key: "weightMaxKg", label: "Weight band high (kg)" },
	{ key: "leanMassFloorKg", label: "Lean mass floor (kg)" },
];

/** The form's field id, which is also the server's error key: `throttle.baselineDays`, `targets.weightMinKg`. */
export const throttlePath = (key: keyof ThrottleSettings) => `throttle.${key}`;
export const targetPath = (key: keyof TargetSettings) => `targets.${key}`;

export const EXCLUDED_TAGS_ID = throttlePath("baselineExcludedTags");
