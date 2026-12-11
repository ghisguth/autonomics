import type { ThrottleDayDto, ThrottleShortSleepDto, ThrottleSignalDto, ThrottleVerdict } from "../../src/api/types";
import { addDays, presetRange } from "../../src/dateRange/range";
import { FROZEN_TODAY } from "./clock";
import { round, seededRandom } from "./random";

/** The default dashboard range: the last 90 days ending on the frozen day. */
export const defaultRange = presetRange(90, FROZEN_TODAY);

const WARMUP_DAYS = 8;

export function signal(verdict: ThrottleVerdict, value: number, baseline: number, threshold: number, lowStatusDays: number | null): ThrottleSignalDto {
	return { verdict, value: round(value), baseline: round(baseline), threshold: round(threshold), baselineCount: 60, previousValue: null, lowStatusDays };
}

function shortSleepOf(random: () => number): ThrottleShortSleepDto {
	const fired = random() < 0.05;
	return { verdict: fired ? "fired" : "clear", shortestSleepS: fired ? 16200 : 23400, nightsInWindow: 2 };
}

/** One throttle day per date of `defaultRange`, built from sine waves plus seeded noise; the first days have no data. */
function buildHistory(): ThrottleDayDto[] {
	const random = seededRandom(20261118);
	const days: ThrottleDayDto[] = [];
	for (let i = 0, date = defaultRange.from; date <= defaultRange.to; i += 1, date = addDays(date, 1)) {
		if (i < WARMUP_DAYS) {
			const none = (): ThrottleSignalDto => ({ verdict: "noData", value: null, baseline: null, threshold: null, baselineCount: 0, previousValue: null, lowStatusDays: null });
			days.push({ date, condition: "unknown", directive: null, hrv: none(), sleep: none(), readiness: none(), shortSleep: { verdict: "noData", shortestSleepS: null, nightsInWindow: 0 } });
			continue;
		}

		const hrv = 50 + 6 * Math.sin(i / 5) + (random() - 0.5) * 6;
		const sleep = 78 + 7 * Math.sin(i / 7 + 1) + (random() - 0.5) * 6;
		const readiness = 60 + 9 * Math.sin(i / 6 + 2) + (random() - 0.5) * 8;
		const hrvSignal = signal(hrv < 45 ? "fired" : "clear", hrv, 50, 45, hrv < 45 ? 3 : 0);
		const sleepSignal = signal(sleep < 72 ? "fired" : "clear", sleep, 78, 72, null);
		const readinessSignal = signal(readiness < 52 ? "fired" : "clear", readiness, 60, 52, null);
		const shortSleep = shortSleepOf(random);
		const fired = [hrvSignal, sleepSignal, readinessSignal, shortSleep].filter((s) => s.verdict === "fired").length;
		// The frozen day is green in the normal scenario, so `red-day` is a visible change of the dashboard.
		const red = fired >= 2 && date !== defaultRange.to;
		days.push({
			date,
			condition: red ? "red" : "green",
			directive: red ? "Keep today easy: two signals fired." : "All clear: train as planned.",
			hrv: hrvSignal,
			sleep: sleepSignal,
			readiness: readinessSignal,
			shortSleep,
		});
	}

	return days;
}

/** `GET /api/throttle/history?from=&to=` over `defaultRange`. */
export const throttleHistory: ThrottleDayDto[] = buildHistory();

/** `GET /api/throttle`: the last day of the history. */
export const throttleToday: ThrottleDayDto = throttleHistory[throttleHistory.length - 1];

/** The `red-day` scenario's today: HRV and sleep fired, so the verdict is red. */
export const throttleRedToday: ThrottleDayDto = {
	...throttleToday,
	condition: "red",
	directive: "Keep today easy: two signals fired.",
	hrv: signal("fired", 41.8, 50, 45, 3),
	sleep: signal("fired", 68.9, 78, 72, null),
	readiness: signal("clear", 57.4, 60, 52, null),
	shortSleep: { verdict: "clear", shortestSleepS: 23400, nightsInWindow: 2 },
};

/** `GET /api/throttle/history` in the `red-day` scenario: the same days with today red. */
export const throttleRedHistory: ThrottleDayDto[] = [...throttleHistory.slice(0, -1), throttleRedToday];
