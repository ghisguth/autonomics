import type { HypothesisDto, HypothesisFitFailure, HypothesisLagDto, HypothesisSeries, HypothesisVerdict, HypothesesResponse } from "../../src/api/types";

/** `GET /api/hypotheses`: invented deterministic tests over 12 weeks ending on the frozen clock's Monday, all five verdicts, one sign-false row, one constant-predictor row, the 10-lag scan with the best at lag 6. Scenario-independent: the API always answers the whole history. */
export const hypotheses: HypothesesResponse = {
	weeks: 12,
	firstWeek: "2026-08-31",
	lastWeek: "2026-11-16",
	familySize: 12,
	tests: [
		evaluated("H1", "leanRatioChange", "vo2MaxChange", 0, 12, 8, 0.46, 0.0000021, 0.000029, "holds", true),
		evaluated("H2", "sleepScore", "vo2MaxChange", 1, 12, 8, 0.33, 0.039, 0.18, "suggestive", true),
		evaluated("H2b", "sleepScore", "hrvLastNight", 0, 12, 8, -0.05, 0.6541, 0.78, "noEffect", true),
		evaluated("H3", "hrvLastNight", "vo2MaxChange", 1, 12, 8, -0.24, 0.078, 0.3, "weak", false),
		evaluated("H4", "loadAerobicHigh", "vo2MaxChange", 6, 12, 7, 0.41, 0.00021, 0.0029, "holds", true),
		unevaluated("H5", "loadAnaerobic", "vo2MaxChange", 1, "insufficientData"),
		evaluated("H6a", "acwr", "restingHrChange", 1, 12, 8, -0.2, 0.058, 0.27, "weak", true),
		evaluated("H6b", "acwr", "hrvChange", 1, 12, 8, 0.08, 0.43, 0.64, "noEffect", true),
		evaluated("H7", "restingHrChange", "vo2MaxChange", 1, 12, 8, 0.37, 0.0028, 0.033, "holds", true),
		evaluated("H8", "totalLoad", "vo2MaxChange", 1, 12, 8, 0.3, 0.026, 0.13, "suggestive", true),
		evaluated("H9a", "weightLossWeek", "sleepScore", 1, 11, 7, -0.18, 0.071, 0.29, "weak", true),
		unevaluated("H9b", "weightLossWeek", "hrvLastNight", 1, "constantPredictor"),
		evaluated("H10", "stressAvg", "sleepScore", 0, 12, 8, 0.48, 0.000074, 0.0013, "holds", true),
		evaluated("H10b", "steps", "hrvLastNight", 0, 12, 8, -0.15, 0.088, 0.31, "weak", true),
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
		windowStart: "2026-08-31",
		windowEnd: "2026-11-16",
		pearsonR,
		coefficient: pearsonR * 0.9,
		standardError: 0.12,
		tStatistic: pearsonR * 4,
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

/** The H4 scan: lags 1 to 10, the best at lag 6, matching the H4 row's `lagWeeks`. */
function lagScan(): HypothesisLagDto[] {
	return Array.from({ length: 10 }, (_, index) => {
		const lagWeeks = index + 1;
		const isBest = lagWeeks === 6;
		const pearsonR = isBest ? 0.41 : 0.33 - index * 0.015;
		return {
			lagWeeks,
			n: 12,
			effectiveN: 7,
			windowStart: "2026-08-31",
			windowEnd: "2026-11-16",
			pearsonR,
			coefficient: pearsonR * 0.9,
			standardError: 0.12,
			tStatistic: pearsonR * 4,
			pRaw: isBest ? 0.00021 : 0.06 + index * 0.025,
			rSquared: pearsonR * pearsonR,
			failure: "none" as const,
			isBest,
		};
	});
}
