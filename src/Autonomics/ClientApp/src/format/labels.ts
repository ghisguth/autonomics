import type { DayTag } from "../api/types";

/** How a status reads at a glance: the chip colour, never the only signal. */
export type Tone = "good" | "caution" | "bad" | "neutral";

/** The map's own value for the key, never one inherited from `Object.prototype` (`constructor`, `toString`). */
function ownValue<T>(map: Readonly<Record<string, T>>, key: string | number): T | undefined {
	return Object.hasOwn(map, key) ? map[key] : undefined;
}

const trainingStatuses: Readonly<Record<number, string>> = {
	0: "No Status",
	1: "Not Enough Data",
	2: "Overreaching",
	3: "Recovery",
	4: "Maintaining",
	5: "Productive",
	6: "Peaking",
	7: "Tapering",
	8: "Unproductive",
	9: "Detraining",
};

const fitnessTrends: Readonly<Record<number, string>> = { 1: "Declining", 2: "Maintaining", 3: "Improving" };

/** Garmin's training status code as its name (`7` is `Tapering`); an unknown code reads `Code <n>`. */
export function trainingStatusLabel(code: number): string {
	return ownValue(trainingStatuses, code) ?? `Code ${code}`;
}

/** Garmin's fitness trend code as its name (`3` is `Improving`); an unknown code reads `Code <n>`. */
export function fitnessTrendLabel(code: number): string {
	return ownValue(fitnessTrends, code) ?? `Code ${code}`;
}

const trainingStatusTones: Readonly<Record<number, Tone>> = { 2: "bad", 4: "good", 5: "good", 6: "good", 8: "caution", 9: "caution" };

const fitnessTrendTones: Readonly<Record<number, Tone>> = { 1: "caution", 3: "good" };

const hrvStatusTones: Readonly<Record<string, Tone>> = { BALANCED: "good", UNBALANCED: "caution", LOW: "bad", POOR: "bad" };

/** The tone of a training status code; Recovery, Tapering, No Status, Not Enough Data and unknown codes are neutral. */
export function trainingStatusTone(code: number): Tone {
	return ownValue(trainingStatusTones, code) ?? "neutral";
}

/** The tone of a fitness trend code; Maintaining and unknown codes are neutral. */
export function fitnessTrendTone(code: number): Tone {
	return ownValue(fitnessTrendTones, code) ?? "neutral";
}

/** The tone of Garmin's HRV status (`BALANCED`); an unknown status is neutral. */
export function hrvStatusTone(status: string): Tone {
	return ownValue(hrvStatusTones, status) ?? "neutral";
}

/** A known HRV status in sentence case (`UNBALANCED` reads `Unbalanced`); an unknown one keeps its raw text. */
export function hrvStatusLabel(status: string): string {
	return ownValue(hrvStatusTones, status) !== undefined ? status.charAt(0) + status.slice(1).toLowerCase() : status;
}

const hrSourceLabels: Readonly<Record<string, string>> = { strap: "Strap", optical: "Optical", unknown: "Unknown" };

/** The HR source as its name (`strap` reads `Strap`); a source not listed reads unchanged. */
export function hrSourceLabel(source: string): string {
	return ownValue(hrSourceLabels, source) ?? source;
}

const loadBalanceFeedbacks: Readonly<Record<string, string>> = {
	ABOVE_TARGETS: "Above targets",
	AEROBIC_HIGH_FOCUS: "High aerobic focus",
	AEROBIC_HIGH_SHORTAGE: "High aerobic shortage",
	AEROBIC_LOW_FOCUS: "Low aerobic focus",
	AEROBIC_LOW_SHORTAGE: "Low aerobic shortage",
	ANAEROBIC_SHORTAGE: "Anaerobic shortage",
	BALANCED: "Balanced",
	BELOW_TARGETS: "Below targets",
};

/** An enum code in sentence case: underscores become spaces (`VERY_HIGH` reads `Very high`). */
function sentenceCase(code: string): string {
	const text = code.replaceAll("_", " ").toLowerCase();
	return text.charAt(0).toUpperCase() + text.slice(1);
}

/** Garmin's training balance feedback (`ANAEROBIC_SHORTAGE`) as its phrase; a code not listed reads in sentence case. */
export function loadBalanceFeedbackLabel(code: string): string {
	return ownValue(loadBalanceFeedbacks, code) ?? sentenceCase(code);
}

const acwrStatusTones: Readonly<Record<string, Tone>> = { OPTIMAL: "good", HIGH: "caution", VERY_HIGH: "bad" };

/** The tone of Garmin's acute:chronic workload status; `LOW` and an unknown status are neutral. */
export function acwrStatusTone(status: string): Tone {
	return ownValue(acwrStatusTones, status) ?? "neutral";
}

/** Garmin's ACWR status (`VERY_HIGH`) in sentence case (`Very high`). */
export function acwrStatusLabel(status: string): string {
	return sentenceCase(status);
}

const dayTagLabels: Readonly<Record<DayTag, string>> = { illness: "Illness", travel: "Travel", alcohol: "Alcohol", injury: "Injury", race: "Race", fast: "Fast" };

/** A day tag as its name (`illness` reads `Illness`). */
export function dayTagLabel(tag: DayTag): string {
	return dayTagLabels[tag];
}

/** The day's tags as their names in the given order; no tags read as `""`. */
export function dayTagList(tags: readonly DayTag[]): string {
	return tags.map(dayTagLabel).join(", ");
}
