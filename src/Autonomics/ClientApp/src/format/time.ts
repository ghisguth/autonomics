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

/** A narrow age for a phone header: `now`, `42m`, `5h` or `3d`; a future instant is `now`. */
export function formatShortAge(instant: string | Date, now: Date): string {
	const seconds = Math.max(0, Math.floor((now.getTime() - new Date(instant).getTime()) / 1000));
	if (seconds < MINUTE_S) {
		return "now";
	}

	if (seconds < HOUR_S) {
		return `${Math.floor(seconds / MINUTE_S)}m`;
	}

	return seconds < DAY_S ? `${Math.floor(seconds / HOUR_S)}h` : `${Math.floor(seconds / DAY_S)}d`;
}

/** The exact instant in the configured calendar zone, `2026-12-09 04:00 PST`. */
export function formatInstant(instant: string | Date, timeZone: string): string {
	const parts = new Intl.DateTimeFormat("en-US", {
		timeZone,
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

const MONTHS = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];

function dayParts(day: string): { year: number; month: string; date: number } {
	const [year, month, date] = day.split("-").map(Number);
	return { year, month: MONTHS[month - 1], date };
}

/** Seconds as whole hours and zero-padded minutes, `43h 00m`; seconds below a minute are dropped. */
export function formatDurationHm(seconds: number): string {
	const minutes = Math.floor(seconds / MINUTE_S);
	return `${Math.floor(minutes / 60)}h ${String(minutes % 60).padStart(2, "0")}m`;
}

/** Seconds as whole hours and minutes without empty parts, `5h`, `1h 30m`, `31m`; a minute count of zero is `0m`. */
export function formatDurationCompact(seconds: number): string {
	const minutes = Math.floor(seconds / MINUTE_S);
	const hours = Math.floor(minutes / 60);
	const rest = minutes % 60;
	if (hours === 0) {
		return `${rest}m`;
	}

	return rest === 0 ? `${hours}h` : `${hours}h ${rest}m`;
}

/** A duration difference with an explicit sign (`+1h 30m`, `-45m`), rounded to whole minutes; zero minutes is `0m`. */
export function formatSignedDuration(seconds: number): string {
	const minutes = Math.round(seconds / MINUTE_S);
	if (minutes === 0) {
		return "0m";
	}

	return `${minutes > 0 ? "+" : "-"}${formatDurationCompact(Math.abs(minutes) * MINUTE_S)}`;
}

/** A `YYYY-MM-DD` day as `Aug 14`, read from its parts. */
export function formatShortDay(day: string): string {
	const { month, date } = dayParts(day);
	return `${month} ${date}`;
}

/** A `YYYY-MM-DD` day as `Mar 7, 2027`, read from its parts. */
export function formatDayYear(day: string): string {
	const { year, month, date } = dayParts(day);
	return `${month} ${date}, ${year}`;
}

/** A `YYYY-MM-DD` day as `08-04`, a narrow column header, read from its parts. */
export function formatMonthDay(day: string): string {
	return day.slice(5);
}

/** An inclusive day range as `Aug 14–16`, `Aug 30 – Sep 5`, or with the years when they differ; read from the parts. */
export function formatDayRange(from: string, to: string): string {
	if (from === to) {
		return formatShortDay(from);
	}

	const a = dayParts(from);
	const b = dayParts(to);
	if (a.year !== b.year) {
		return `${a.month} ${a.date}, ${a.year} – ${b.month} ${b.date}, ${b.year}`;
	}

	return a.month === b.month ? `${a.month} ${a.date}–${b.date}` : `${a.month} ${a.date} – ${b.month} ${b.date}`;
}

/** Seconds as a clock, `4:32` or `1:02:05` from one hour; rounded to whole seconds first, so `59.6` is `1:00`, never `0:60`. */
export function formatClock(seconds: number): string {
	const total = Math.round(seconds);
	const hours = Math.floor(total / HOUR_S);
	const minutes = Math.floor((total % HOUR_S) / MINUTE_S);
	const rest = String(total % MINUTE_S).padStart(2, "0");
	return hours > 0 ? `${hours}:${String(minutes).padStart(2, "0")}:${rest}` : `${minutes}:${rest}`;
}

/** A pace in seconds per kilometre as `5:31/km`. */
export function formatPace(secondsPerKm: number): string {
	return `${formatClock(secondsPerKm)}/km`;
}
