import type { DailyWellnessDto, Vo2TrendDto, WellnessResponse } from "../api/types";

/** A stored day with no value in any column. */
export function emptyDay(date: string): DailyWellnessDto {
	return {
		date,
		bpSystolic: null,
		bpDiastolic: null,
		restingHrBpm: null,
		maxHrBpm: null,
		spo2AvgPercent: null,
		spo2LowestPercent: null,
		spo2SleepAvgPercent: null,
		respirationWakingAvg: null,
		respirationSleepAvg: null,
		readinessScore: null,
		recoveryTimeH: null,
		hrvLastNightMs: null,
		hrv7dAvgMs: null,
		hrvStatus: null,
		hrvBaselineLowUpperMs: null,
		hrvBaselineBalancedLowMs: null,
		hrvBaselineBalancedUpperMs: null,
		sleepScore: null,
		sleepS: null,
		sleepDeepPercent: null,
		sleepRemPercent: null,
		sleepStressAvg: null,
		stressAvg: null,
		bodyBatteryCharged: null,
		bodyBatteryDrained: null,
		vo2Max: null,
		fitnessAge: null,
		heatAcclimationPercent: null,
		altitudeAcclimationPercent: null,
		loadAerobicLow: null,
		loadAerobicHigh: null,
		loadAnaerobic: null,
		loadAerobicLowTargetMin: null,
		loadAerobicLowTargetMax: null,
		loadAerobicHighTargetMin: null,
		loadAerobicHighTargetMax: null,
		loadAnaerobicTargetMin: null,
		loadAnaerobicTargetMax: null,
		loadBalanceFeedback: null,
		acwr: null,
		acuteLoad: null,
		chronicLoad: null,
		acuteLoadOptimalMin: null,
		acuteLoadOptimalMax: null,
		acwrStatus: null,
		trainingStatus: null,
		fitnessTrend: null,
		steps: null,
		stepGoal: null,
		vigorousMinutes: null,
		activeKcal: null,
		bmrKcal: null,
		hydrationMl: null,
		sweatLossMl: null,
	};
}

/** Invented numbers: a full day, a day with a row but no value, and a day with a few values. */
export const wellnessDays: DailyWellnessDto[] = [
	{
		...emptyDay("2026-11-10"),
		vo2Max: 51.2,
		fitnessAge: 31,
		acwr: 1.12,
		trainingStatus: 7,
		fitnessTrend: 3,
		sleepScore: 82,
		sleepS: 27_000,
		sleepDeepPercent: 18.5,
		sleepRemPercent: 22.1,
		hrvLastNightMs: 48.4,
		hrvStatus: "BALANCED",
		steps: 10_432,
	},
	emptyDay("2026-11-11"),
	{ ...emptyDay("2026-11-12"), vo2Max: 51.4, acwr: 0, sleepScore: 0, sleepS: 25_200 },
];

export const vo2Trend: Vo2TrendDto = {
	days: [
		{ date: "2026-11-10", vo2Max: 51.2, rollingMean: 51.0, slope: 0.1 },
		{ date: "2026-11-11", vo2Max: null, rollingMean: 51.1, slope: 0.1 },
		{ date: "2026-11-12", vo2Max: 51.4, rollingMean: 51.2, slope: 0.1 },
	],
	phases: [
		{ kind: "improvement", start: "2026-10-20", end: "2026-11-11", days: 23, startMean: 50.1, endMean: 51.1, change: 1, loadAerobicHighAvg: 62.5, loadAerobicLowAvg: null, stressAvg: 27.3, hrvLastNightMsAvg: 47.8 },
		{ kind: "decline", start: "2026-11-12", end: "2026-11-30", days: 19, startMean: 51.2, endMean: 50.8, change: -0.4, loadAerobicHighAvg: null, loadAerobicLowAvg: null, stressAvg: null, hrvLastNightMsAvg: null },
	],
};

export function wellnessResponse(metrics: string[], withTrend = true): WellnessResponse {
	return { from: "2026-11-10", to: "2026-11-12", metrics, days: wellnessDays, vo2Trend: withTrend ? vo2Trend : null };
}
