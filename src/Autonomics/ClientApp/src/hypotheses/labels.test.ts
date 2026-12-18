import { describe, expect, it } from "vitest";
import { HYPOTHESIS_SERIES, HYPOTHESIS_VERDICTS } from "../api/types";
import { lagText, seriesLabels, statementFor, verdictLabels, weekRange } from "./labels";

describe("hypotheses labels", () => {
	it("names every series in a plain phrase", () => {
		expect(Object.keys(seriesLabels).sort()).toEqual([...HYPOTHESIS_SERIES].sort());
	});

	it("builds the statement from the wire phrases, predictor first and capitalized", () => {
		expect(statementFor("stressAvg", "sleepScore")).toBe("Stress → sleep score");
		expect(statementFor("sleepScore", "hrvLastNight")).toBe("Sleep score → HRV last night");
		expect(statementFor("leanRatioChange", "vo2MaxChange")).toBe("Lean ratio change → VO2 max change");
		expect(statementFor("loadAerobicHigh3WeekMean", "vo2MaxChange")).toBe("3-week mean high aerobic load → VO2 max change");
		expect(statementFor("stressAvg", "sleepDurationHours")).toBe("Stress → sleep duration");
	});

	it("reads outcomes in lower case while predictors stay capitalized, acronyms intact", () => {
		expect(statementFor("stressAvg", "steps")).toBe("Stress → steps");
		expect(statementFor("restingHrChange", "hrvLastNight")).toBe("Resting HR change → HRV last night");
		expect(statementFor("vo2MaxChange", "loadAerobicHigh")).toBe("VO2 max change → high aerobic load");
	});

	it("joins the header weeks with formatDayRange, and an em dash while the API has no weeks", () => {
		expect(weekRange("2025-11-24", "2026-11-16")).toBe("Nov 24, 2025 – Nov 16, 2026");
		expect(weekRange("2026-08-31", "2026-11-16")).toBe("Aug 31 – Nov 16");
		expect(weekRange(null, null)).toBe("—");
	});

	it("reads the lag as same week at 0 and weeks later otherwise", () => {
		expect(lagText(0)).toBe("same week");
		expect(lagText(1)).toBe("1 wk later");
		expect(lagText(2)).toBe("2 wk later");
	});

	it("labels and tones every verdict, reusing the runs wording for insufficient data", () => {
		expect(Object.keys(verdictLabels).sort()).toEqual([...HYPOTHESIS_VERDICTS].sort());
		expect(verdictLabels.holds).toEqual({ label: "Holds", tone: "good" });
		expect(verdictLabels.suggestive).toEqual({ label: "Suggestive", tone: "caution" });
		expect(verdictLabels.weak).toEqual({ label: "Weak", tone: "neutral" });
		expect(verdictLabels.noEffect).toEqual({ label: "No effect", tone: "neutral" });
		expect(verdictLabels.insufficientData.label).toBe("Not enough data");
		expect(verdictLabels.insufficientData.tone).toBe("neutral");
	});
});
