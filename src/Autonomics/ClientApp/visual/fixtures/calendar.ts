import { addDays } from "../../src/dateRange/range";
import { defaultRange } from "./throttle";

/** Every calendar day of the default range (90 days ending on the frozen day), ascending. */
export const rangeDays: readonly string[] = Array.from({ length: 90 }, (_, index) => addDays(defaultRange.from, index));

/** The weekday of a `YYYY-MM-DD` date: 0 Sunday to 6 Saturday. */
export function weekdayOf(date: string): number {
	return new Date(`${date}T00:00:00Z`).getUTCDay();
}

/** The Monday of the week that holds `date`. */
export function mondayOf(date: string): string {
	return addDays(date, -((weekdayOf(date) + 6) % 7));
}

/** The position of `date` in the default range (0 for its first day). */
export function dayIndexOf(date: string): number {
	return rangeDays.indexOf(date);
}
