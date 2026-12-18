import type { ThrottleDayDto, ThrottleHrvFallingDto, ThrottleSettings, ThrottleShortSleepDto, ThrottleSignalDto, ThrottleVerdict } from "../api/types";

/** Invented numbers shared by the throttle tests; never the calibration or local data. */
export const throttleSettings: ThrottleSettings = {
	minimumSignals: 2,
	baselineDays: 60,
	baselineGapDays: 28,
	baselineExcludedTags: [],
	minimumBaselineDays: 21,
	hrvAverageDays: 7,
	hrvSdMultiplier: 1,
	hrvStatusDays: 5,
	hrvStatusMinimumDays: 3,
	sleepAverageDays: 3,
	sleepFloorPercentile: 20,
	readinessAverageDays: 3,
	readinessFloorPercentile: 20,
	shortSleepHours: 5,
	shortSleepNights: 2,
	hrvFallingDays: 5,
	hrvFallingSdMultiplier: 0.5,
	hrvIntervalsFloorMs: null,
};

export function signal(verdict: ThrottleVerdict, overrides: Partial<ThrottleSignalDto> = {}): ThrottleSignalDto {
	return { verdict, value: null, baseline: null, threshold: null, baselineCount: 0, previousValue: null, lowStatusDays: null, ...overrides };
}

export function shortSleep(verdict: ThrottleVerdict, overrides: Partial<ThrottleShortSleepDto> = {}): ThrottleShortSleepDto {
	return { verdict, shortestSleepS: null, nightsInWindow: 0, ...overrides };
}

export function hrvFalling(verdict: ThrottleVerdict, overrides: Partial<ThrottleHrvFallingDto> = {}): ThrottleHrvFallingDto {
	return { verdict, previousValue: null, dropThreshold: null, lastNightMs: null, ...overrides };
}

/** All three signals clear, with values and thresholds; the overnight data is as fresh as the day. */
export const greenDay: ThrottleDayDto = {
	date: "2026-10-15",
	condition: "green",
	directive: "Directive for a green day, as the API words it.",
	hrv: signal("clear", { value: 52.34, baseline: 50.12, threshold: 44.56, baselineCount: 58, lowStatusDays: 1 }),
	sleep: signal("clear", { value: 81.6, baseline: 78.25, threshold: 70.2, baselineCount: 60 }),
	readiness: signal("clear", { value: 64.5, baseline: 60.05, threshold: 48.8, baselineCount: 59, previousValue: 62.18 }),
	shortSleep: shortSleep("clear", { shortestSleepS: 23400, nightsInWindow: 2 }),
	hrvFalling: hrvFalling("clear", { previousValue: 55, dropThreshold: 3.4, lastNightMs: 50.1 }),
	latestOvernightDate: "2026-10-15",
	trainingCalendar: null,
};

/** Red because HRV fired alone; the sleep and readiness values are above nothing that fired. */
export const redDay: ThrottleDayDto = {
	date: "2026-10-16",
	condition: "red",
	directive: "Directive for a red day, as the API words it.",
	hrv: signal("fired", { value: 40.04, baseline: 50.12, threshold: 44.56, baselineCount: 58, lowStatusDays: 4 }),
	sleep: signal("clear", { value: 79.5, baseline: 78.25, threshold: 70.2, baselineCount: 60 }),
	readiness: signal("clear", { value: 61.5, baseline: 60.05, threshold: 48.8, baselineCount: 59, previousValue: 60.15 }),
	shortSleep: shortSleep("clear", { shortestSleepS: 22800, nightsInWindow: 2 }),
	hrvFalling: hrvFalling("clear", { previousValue: 48.2, dropThreshold: 3.1, lastNightMs: 38.9 }),
	latestOvernightDate: "2026-10-16",
	trainingCalendar: null,
};

/** Nothing to judge: every signal without data. */
export const unknownDay: ThrottleDayDto = {
	date: "2026-10-17",
	condition: "unknown",
	directive: null,
	hrv: signal("noData"),
	sleep: signal("noData"),
	readiness: signal("noData"),
	shortSleep: shortSleep("noData"),
	hrvFalling: hrvFalling("noData"),
	latestOvernightDate: "2026-10-17",
	trainingCalendar: null,
};
