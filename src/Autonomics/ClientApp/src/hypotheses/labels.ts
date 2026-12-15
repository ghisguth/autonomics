import type { HypothesisSeries, HypothesisVerdict } from "../api/types";
import type { Tone } from "../format/labels";
import { verdicts } from "../runs/verdicts";

/** The plain phrase for each series, so a statement reads like the question and cannot drift from the wire's enums. */
export const seriesLabels: Record<HypothesisSeries, string> = {
	vo2MaxChange: "VO2 max change",
	leanRatioChange: "Lean ratio change",
	sleepScore: "sleep score",
	hrvLastNight: "HRV last night",
	loadAerobicHigh: "High aerobic load",
	loadAnaerobic: "Anaerobic load",
	acwr: "ACWR",
	restingHrChange: "Resting HR change",
	hrvChange: "HRV change",
	totalLoad: "Total load",
	weightLossWeek: "Weekly weight loss",
	stressAvg: "Stress",
	steps: "Steps",
};

/** The plain statement of a test: its predictor phrase (capitalized) and its outcome phrase, `Stress → sleep score`. */
export function statementFor(predictor: HypothesisSeries, outcome: HypothesisSeries): string {
	const phrase = seriesLabels[predictor];
	return `${phrase.charAt(0).toUpperCase()}${phrase.slice(1)} → ${seriesLabels[outcome]}`;
}

/** The lag column: `same week` at 0, `<n> wk later` otherwise; H4 reads the best lag of its 1-10 scan. */
export function lagText(key: string, lagWeeks: number): string {
	if (key === "H4") {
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
