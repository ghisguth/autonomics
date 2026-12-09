import { TIME_ZONE } from "../dateRange/range";

const MINUTE_S = 60;
const HOUR_S = 3600;
const DAY_S = 86_400;

/** How long before `now` an instant was, as `just now`, `5 min ago`, `2 h ago` or `3 d ago`; a future instant is `just now`. */
export function formatAge(instant: string | Date, now: Date): string {
	const seconds = Math.max(0, Math.floor((now.getTime() - new Date(instant).getTime()) / 1000));
	if (seconds < MINUTE_S) {
		return "just now";
	}

	if (seconds < HOUR_S) {
		return `${Math.floor(seconds / MINUTE_S)} min ago`;
	}

	if (seconds < DAY_S) {
		return `${Math.floor(seconds / HOUR_S)} h ago`;
	}

	return `${Math.floor(seconds / DAY_S)} d ago`;
}

/** The exact instant in the user's zone, `2026-12-09 04:00 PST`. */
export function formatInstant(instant: string | Date): string {
	const parts = new Intl.DateTimeFormat("en-US", {
		timeZone: TIME_ZONE,
		year: "numeric",
		month: "2-digit",
		day: "2-digit",
		hour: "2-digit",
		minute: "2-digit",
		hourCycle: "h23",
		timeZoneName: "short",
	}).formatToParts(new Date(instant));
	const part = (type: string) => parts.find((p) => p.type === type)?.value ?? "";
	return `${part("year")}-${part("month")}-${part("day")} ${part("hour")}:${part("minute")} ${part("timeZoneName")}`;
}

/** A `YYYY-MM-DD` calendar day as `Thu, Oct 15`, read from its parts so the browser's zone never shifts it. */
export function formatLocalDay(day: string): string {
	const [year, month, date] = day.split("-").map(Number);
	return new Intl.DateTimeFormat("en-US", { timeZone: "UTC", weekday: "short", month: "short", day: "numeric" }).format(new Date(Date.UTC(year, month - 1, date)));
}
