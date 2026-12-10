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
