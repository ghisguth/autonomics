import type { HypothesisSeries, HypothesisVerdict } from "../api/types";
import type { Tone } from "../format/labels";
import { formatDayRange } from "../format/time";
import { verdicts } from "../runs/verdicts";

/** The plain phrase for each series, so a statement reads like the question and cannot drift from the wire's enums. One case rule: phrases read lower case except acronym tokens (VO2, HRV, ACWR, HR); `statementFor` capitalizes the predictor's first letter and the outcome reads as stored. */
export const seriesLabels: Record<HypothesisSeries, string> = {
	vo2MaxChange: "VO2 max change",
	leanRatioChange: "lean ratio change",
	sleepScore: "sleep score",
	hrvLastNight: "HRV last night",
	loadAerobicHigh: "high aerobic load",
	loadAnaerobic: "anaerobic load",
	acwr: "ACWR",
	restingHrChange: "resting HR change",
	hrvChange: "HRV change",
	totalLoad: "total load",
	weightLossWeek: "weekly weight loss",
	stressAvg: "stress",
	steps: "steps",
};

/** The plain statement of a test: its predictor phrase (capitalized) and its outcome phrase, `Stress → sleep score`. */
export function statementFor(predictor: HypothesisSeries, outcome: HypothesisSeries): string {
	const phrase = seriesLabels[predictor];
	return `${phrase.charAt(0).toUpperCase()}${phrase.slice(1)} → ${seriesLabels[outcome]}`;
}

/** The header's week range as one inclusive `formatDayRange`; an em dash while the API has no weeks. */
export function weekRange(firstWeek: string | null, lastWeek: string | null): string {
	return firstWeek === null || lastWeek === null ? "—" : formatDayRange(firstWeek, lastWeek);
}

/** The tests whose verdict reads a lag scan: H4's lag column shows the best lag of its 1-10 scan, and its row and card carry the scan toggle. */
export const lagScanTests: Record<string, true> = { H4: true };

/** The lag column: `same week` at 0, `<n> wk later` otherwise; a lag-scan test reads the best lag of its 1-10 scan. */
export function lagText(key: string, lagWeeks: number): string {
	if (lagScanTests[key] === true) {
		return `best ${lagWeeks} of 1-10 wks`;
	}

	return lagWeeks === 0 ? "same week" : `${lagWeeks} wk later`;
}

/** The verdict chip: the label and tone M4.3's design named; `Not enough data` reuses the runs wording. */
export const verdictLabels: Record<HypothesisVerdict, { label: string; tone: Tone }> = {
	holds: { label: "Holds", tone: "good" },
	suggestive: { label: "Suggestive", tone: "caution" },
	weak: { label: "Weak", tone: "neutral" },
	noEffect: { label: "No effect", tone: "neutral" },
	insufficientData: { label: verdicts.insufficientData.label, tone: "neutral" },
};
