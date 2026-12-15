import { describe, expect, it } from "vitest";
import { HYPOTHESIS_SERIES, HYPOTHESIS_VERDICTS } from "../api/types";
import { lagText, seriesLabels, statementFor, verdictLabels } from "./labels";

describe("hypotheses labels", () => {
	it("names every series in a plain phrase", () => {
		expect(Object.keys(seriesLabels).sort()).toEqual([...HYPOTHESIS_SERIES].sort());
	});

	it("builds the statement from the wire phrases, predictor first and capitalized", () => {
		expect(statementFor("stressAvg", "sleepScore")).toBe("Stress → sleep score");
		expect(statementFor("sleepScore", "hrvLastNight")).toBe("Sleep score → HRV last night");
		expect(statementFor("leanRatioChange", "vo2MaxChange")).toBe("Lean ratio change → VO2 max change");
		expect(statementFor("loadAerobicHigh", "vo2MaxChange")).toBe("High aerobic load → VO2 max change");
	});

	it("reads the lag as same week, weeks later, or the H4 best of the scan", () => {
		expect(lagText("H10", 0)).toBe("same week");
		expect(lagText("H2", 1)).toBe("1 wk later");
		expect(lagText("H8", 2)).toBe("2 wk later");
		expect(lagText("H4", 4)).toBe("best 4 of 1-10 wks");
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
