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
	return trainingStatuses[code] ?? `Code ${code}`;
}

/** Garmin's fitness trend code as its name (`3` is `Improving`); an unknown code reads `Code <n>`. */
export function fitnessTrendLabel(code: number): string {
	return fitnessTrends[code] ?? `Code ${code}`;
}
