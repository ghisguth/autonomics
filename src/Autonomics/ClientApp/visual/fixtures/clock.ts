import { todayIn } from "../../src/dateRange/range";

/** The instant every visual test freezes `Date` at: a Wednesday noon, Pacific time. Never the real clock. */
export const FROZEN_NOW = "2026-11-18T12:00:00-08:00";

/** `FROZEN_NOW` as a `Date`. */
export const frozenDate = new Date(FROZEN_NOW);

/** The Pacific calendar day at `FROZEN_NOW` (`YYYY-MM-DD`). */
export const FROZEN_TODAY = todayIn(frozenDate);

/** An ISO instant `minutes` before `FROZEN_NOW`. */
export function minutesBeforeNow(minutes: number): string {
	return new Date(frozenDate.getTime() - minutes * 60_000).toISOString();
}
