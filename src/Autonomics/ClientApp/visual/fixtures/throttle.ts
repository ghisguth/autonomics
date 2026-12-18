import type { ThrottleDayDto, ThrottleHrvFallingDto, ThrottleShortSleepDto, ThrottleSignalDto, ThrottleVerdict } from "../../src/api/types";
import { addDays, presetRange } from "../../src/dateRange/range";
import { FROZEN_TODAY } from "./clock";
import { round, seededRandom } from "./random";

/** The default dashboard range: the last 90 days ending on the frozen day. */
export const defaultRange = presetRange(90, FROZEN_TODAY);

const WARMUP_DAYS = 8;

/** The block every history day sits in: week 1 starts on the range's first day and the default 8-week wave repeats. */
const CALENDAR_WAVE = ["build", "build", "build", "deload", "push", "push", "push", "test"] as const;

function calendarFor(dayIndex: number) {
	const weekNumber = Math.floor(dayIndex / 7) + 1;
	return { blockName: "Base block", weekNumber, weekType: CALENDAR_WAVE[(weekNumber - 1) % CALENDAR_WAVE.length], retestDate: null, daysUntilRetest: null };
}

export function signal(verdict: ThrottleVerdict, value: number, baseline: number, threshold: number, lowStatusDays: number | null): ThrottleSignalDto {
	return { verdict, value: round(value), baseline: round(baseline), threshold: round(threshold), baselineCount: 60, previousValue: null, lowStatusDays };
}

function shortSleepOf(random: () => number): ThrottleShortSleepDto {
	const fired = random() < 0.05;
	return { verdict: fired ? "fired" : "clear", shortestSleepS: fired ? 16200 : 23400, nightsInWindow: 2 };
}

function hrvFallingOf(random: () => number, hrv: number): ThrottleHrvFallingDto {
	const fired = random() < 0.03;
	return { verdict: fired ? "fired" : "clear", previousValue: round(hrv + 2 + random() * 3), dropThreshold: round(2.5 + random()), lastNightMs: round(hrv - (fired ? 8 : 0)) };
}

/** The product rule (ANALYTICS.md): Red when HRV fires, or when sleep and readiness both fire; short sleep never votes. */
export function isRed(hrv: ThrottleSignalDto, sleep: ThrottleSignalDto, readiness: ThrottleSignalDto): boolean {
	return hrv.verdict === "fired" || (sleep.verdict === "fired" && readiness.verdict === "fired");
}

/** The directive text of the product for a condition (ANALYTICS.md): the hold-intervals clause lists the fired non-voting reasons in order. */
export function directiveOf(red: boolean, shortSleep: ThrottleShortSleepDto, hrvFalling: ThrottleHrvFallingDto): string {
	if (red) {
		return "Z1/Z2 cardio only, about 30% fewer working sets (3 to 2) at the same working weights.";
	}

	const holds = [shortSleep.verdict === "fired" ? "short sleep" : null, hrvFalling.verdict === "fired" ? "HRV falling" : null].filter((reason) => reason !== null);
	return holds.length === 0 ? "Z4/Z5 work cleared, 100% strength volume." : `Threshold and 100% strength cleared; hold intervals (${holds.join(", ")}).`;
}

/** One throttle day per date of `defaultRange`, built from sine waves plus seeded noise; the first days have no data. */
function buildHistory(): ThrottleDayDto[] {
	const random = seededRandom(20261118);
	const days: ThrottleDayDto[] = [];
	for (let i = 0, date = defaultRange.from; date <= defaultRange.to; i += 1, date = addDays(date, 1)) {
		if (i < WARMUP_DAYS) {
			const none = (): ThrottleSignalDto => ({ verdict: "noData", value: null, baseline: null, threshold: null, baselineCount: 0, previousValue: null, lowStatusDays: null });
			days.push({
				date,
				condition: "unknown",
				directive: null,
				hrv: none(),
				sleep: none(),
				readiness: none(),
				shortSleep: { verdict: "noData", shortestSleepS: null, nightsInWindow: 0 },
				hrvFalling: { verdict: "noData", previousValue: null, dropThreshold: null, lastNightMs: null },
				latestOvernightDate: date,
				trainingCalendar: calendarFor(i),
			});
			continue;
		}

		// The frozen day is calm in the normal scenario, so the `red-day` scenario is a visible change of the dashboard.
		const calm = date === defaultRange.to;
		const hrv = calm ? 52 + random() : 50 + 6 * Math.sin(i / 5) + (random() - 0.5) * 6;
		const sleep = calm ? 80 + random() : 78 + 7 * Math.sin(i / 7 + 1) + (random() - 0.5) * 6;
		const readiness = calm ? 63 + random() : 60 + 9 * Math.sin(i / 6 + 2) + (random() - 0.5) * 8;
		const hrvSignal = signal(hrv < 45 ? "fired" : "clear", hrv, 50, 45, hrv < 45 ? 3 : 0);
		const sleepSignal = signal(sleep < 72 ? "fired" : "clear", sleep, 78, 72, null);
		const readinessSignal = signal(readiness < 52 ? "fired" : "clear", readiness, 60, 52, null);
		const shortSleep = shortSleepOf(random);
		const hrvFalling = hrvFallingOf(random, hrv);
		const red = isRed(hrvSignal, sleepSignal, readinessSignal);
		days.push({
			date,
			condition: red ? "red" : "green",
			directive: directiveOf(red, shortSleep, hrvFalling),
			hrv: hrvSignal,
			sleep: sleepSignal,
			readiness: readinessSignal,
			shortSleep,
			hrvFalling,
			latestOvernightDate: date,
			trainingCalendar: calendarFor(i),
		});
	}

	return days;
}

/** `GET /api/throttle/history?from=&to=` over `defaultRange`. */
export const throttleHistory: ThrottleDayDto[] = buildHistory();

/** `GET /api/throttle`: the last day of the history. */
export const throttleToday: ThrottleDayDto = throttleHistory[throttleHistory.length - 1];

/** The `empty` scenario's today: nothing to judge (the first `WARMUP_DAYS` of the history are `unknown`); the overnight data is as fresh as the day, so the caution line never renders. */
export const throttleUnknownToday: ThrottleDayDto = { ...throttleHistory[0], date: defaultRange.to, latestOvernightDate: defaultRange.to };

/** The `red-day` scenario's today: HRV and sleep fired, so the verdict is red. */
export const throttleRedToday: ThrottleDayDto = {
	...throttleToday,
	condition: "red",
	directive: "Z1/Z2 cardio only, about 30% fewer working sets (3 to 2) at the same working weights.",
	hrv: signal("fired", 41.8, 50, 45, 3),
	sleep: signal("fired", 68.9, 78, 72, null),
	readiness: signal("clear", 57.4, 60, 52, null),
	shortSleep: { verdict: "clear", shortestSleepS: 23400, nightsInWindow: 2 },
	hrvFalling: { verdict: "clear", previousValue: 49.6, dropThreshold: 3.1, lastNightMs: 41.8 },
};

/** `GET /api/throttle/history` in the `red-day` scenario: the same days with today red. */
export const throttleRedHistory: ThrottleDayDto[] = [...throttleHistory.slice(0, -1), throttleRedToday];
