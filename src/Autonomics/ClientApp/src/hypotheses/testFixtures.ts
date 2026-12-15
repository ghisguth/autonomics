import type { HypothesisDto, HypothesisFitFailure, HypothesisLagDto, HypothesisSeries, HypothesisVerdict, HypothesesResponse } from "../api/types";

/** An invented deterministic hypotheses report for vitest: 14 tests in the API's order, all five verdicts, one sign-false row. */
export const hypotheses: HypothesesResponse = {
	weeks: 52,
	firstWeek: "2025-11-24",
	lastWeek: "2026-11-16",
	familySize: 12,
	tests: [
		evaluated("H1", "leanRatioChange", "vo2MaxChange", 0, 50, 18, 0.42, 5e-7, 7e-6, "holds", true),
		evaluated("H2", "sleepScore", "vo2MaxChange", 1, 49, 17, 0.31, 0.04123, 0.19, "suggestive", true),
		evaluated("H2b", "sleepScore", "hrvLastNight", 0, 51, 19, -0.04, 0.6766474974628789, 0.79, "noEffect", true),
		evaluated("H3", "hrvLastNight", "vo2MaxChange", 1, 48, 16, -0.22, 0.083, 0.31, "weak", false),
		evaluated("H4", "loadAerobicHigh", "vo2MaxChange", 4, 47, 15, 0.38, 0.00031, 0.0043, "holds", true),
		unevaluated("H5", "loadAnaerobic", "vo2MaxChange", 1, "insufficientData"),
		evaluated("H6a", "acwr", "restingHrChange", 1, 50, 18, -0.19, 0.062, 0.28, "weak", true),
		evaluated("H6b", "acwr", "hrvChange", 1, 50, 18, 0.07, 0.41, 0.62, "noEffect", true),
		evaluated("H7", "restingHrChange", "vo2MaxChange", 1, 49, 17, 0.35, 0.0031, 0.036, "holds", true),
		evaluated("H8", "totalLoad", "vo2MaxChange", 1, 51, 19, 0.29, 0.028, 0.14, "suggestive", true),
		evaluated("H9a", "weightLossWeek", "sleepScore", 1, 44, 14, -0.17, 0.074, 0.3, "weak", true),
		unevaluated("H9b", "weightLossWeek", "hrvLastNight", 1, "constantPredictor"),
		evaluated("H10", "stressAvg", "sleepScore", 0, 52, 20, 0.44, 0.00009, 0.0018, "holds", true),
		evaluated("H10b", "steps", "hrvLastNight", 0, 52, 20, -0.16, 0.091, 0.32, "weak", true),
	],
	aerobicHighLagScan: lagScan(),
};

/** One test the API evaluated: every field filled, the window spanning the report. */
function evaluated(
	key: string,
	predictor: HypothesisSeries,
	outcome: HypothesisSeries,
	lagWeeks: number,
	n: number,
	effectiveN: number,
	pearsonR: number,
	pRaw: number,
	pAdjusted: number,
	verdict: HypothesisVerdict,
	signAsExpected: boolean,
): HypothesisDto {
	return {
		key,
		predictor,
		outcome,
		lagWeeks,
		n,
		effectiveN,
		windowStart: "2025-11-24",
		windowEnd: "2026-11-16",
		pearsonR,
		coefficient: pearsonR * 0.8,
		standardError: 0.1,
		tStatistic: pearsonR * 5,
		pRaw,
		rSquared: pearsonR * pearsonR,
		failure: "none",
		pAdjusted,
		verdict,
		signAsExpected,
	};
}

/** One test the API could not evaluate: every measured field null, the failure named. */
function unevaluated(key: string, predictor: HypothesisSeries, outcome: HypothesisSeries, lagWeeks: number, failure: HypothesisFitFailure): HypothesisDto {
	return {
		key,
		predictor,
		outcome,
		lagWeeks,
		n: 0,
		effectiveN: 0,
		windowStart: null,
		windowEnd: null,
		pearsonR: null,
		coefficient: null,
		standardError: null,
		tStatistic: null,
		pRaw: null,
		rSquared: null,
		failure,
		pAdjusted: null,
		verdict: "insufficientData",
		signAsExpected: null,
	};
}

/** The H4 scan: lags 1 to 10, the best at lag 4, matching the H4 row's `lagWeeks`. */
function lagScan(): HypothesisLagDto[] {
	return Array.from({ length: 10 }, (_, index) => {
		const lagWeeks = index + 1;
		const isBest = lagWeeks === 4;
		const pearsonR = isBest ? 0.38 : 0.3 - index * 0.02;
		return {
			lagWeeks,
			n: 47,
			effectiveN: 15,
			windowStart: "2025-11-24",
			windowEnd: "2026-11-16",
			pearsonR,
			coefficient: pearsonR * 0.8,
			standardError: 0.1,
			tStatistic: pearsonR * 5,
			pRaw: isBest ? 0.00031 : 0.05 + index * 0.03,
			rSquared: pearsonR * pearsonR,
			failure: "none" as const,
			isBest,
		};
	});
}
