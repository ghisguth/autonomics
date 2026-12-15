export const RANGE_PRESETS = [30, 60, 90, 180, 365] as const;
export type RangePreset = (typeof RANGE_PRESETS)[number];
export const DEFAULT_PRESET: RangePreset = 90;

/** The API refuses ranges longer than this many days (DateRange, M1.8). */
export const MAX_RANGE_DAYS = 3660;

/** The earliest day the picker commits: a year typed digit by digit passes through 0002, 0020 and 0202, and no data predates 2000. */
export const MIN_DAY = "2000-01-01";

/** The URL parameters that make up the range; nav links carry these and nothing else. */
export const RANGE_PARAMS = ["range", "from", "to"] as const;

/** An inclusive range of `YYYY-MM-DD` days; `preset` is the rolling length in days, `null` for a custom range. */
export interface DateRange {
	readonly from: string;
	readonly to: string;
	readonly preset: RangePreset | null;
}

const DAY_MS = 86_400_000;
const datePattern = /^(\d{4})-(\d{2})-(\d{2})$/;

/** The calendar day at `now` in `timeZone`, as `YYYY-MM-DD`. */
export function todayIn(now: Date, timeZone: string): string {
	const parts = new Intl.DateTimeFormat("en-US", { timeZone, year: "numeric", month: "2-digit", day: "2-digit" }).formatToParts(now);
	const part = (type: string) => parts.find((p) => p.type === type)?.value ?? "";
	return `${part("year")}-${part("month")}-${part("day")}`;
}

function toUtcMs(date: string): number | null {
	const match = datePattern.exec(date);
	if (!match) {
		return null;
	}

	const [year, month, day] = [Number(match[1]), Number(match[2]), Number(match[3])];
	const ms = Date.UTC(year, month - 1, day);
	const check = new Date(ms);
	return check.getUTCFullYear() === year && check.getUTCMonth() === month - 1 && check.getUTCDate() === day ? ms : null;
}

/** A whole day the picker commits: a real `YYYY-MM-DD` from `MIN_DAY` through `today`. */
export function isPickableDay(day: string, today: string): boolean {
	return toUtcMs(day) !== null && day >= MIN_DAY && day <= today;
}

function fromUtcMs(ms: number): string {
	return new Date(ms).toISOString().slice(0, 10);
}

/** Calendar-day arithmetic on `Date.UTC` parts, so daylight-saving changes never move a day. */
export function addDays(date: string, days: number): string {
	const ms = toUtcMs(date);
	if (ms === null) {
		throw new RangeError(`Not a YYYY-MM-DD date: ${date}`);
	}

	return fromUtcMs(ms + days * DAY_MS);
}

/** The current day: `home`, or `serverToday` when the server's current day is exactly the day after `home` (the watch's day after an eastward trip); every other server day leaves `home` alone. */
export function currentDay(home: string, serverToday: string | null): string {
	return serverToday === addDays(home, 1) ? serverToday : home;
}

/** The rolling range of `days` days ending on `today` (inclusive). */
export function presetRange(preset: RangePreset, today: string): DateRange {
	return { from: addDays(today, 1 - preset), to: today, preset };
}

function isPreset(days: number): days is RangePreset {
	return (RANGE_PRESETS as readonly number[]).includes(days);
}

function parsePreset(value: string | null): RangePreset | null {
	const match = value === null ? null : /^(\d+)d$/.exec(value);
	const days = match ? Number(match[1]) : NaN;
	return isPreset(days) ? days : null;
}

function parseCustom(from: string | null, to: string | null): DateRange | null {
	const fromMs = from === null ? null : toUtcMs(from);
	const toMs = to === null ? null : toUtcMs(to);
	if (from === null || to === null || fromMs === null || toMs === null || fromMs > toMs || (toMs - fromMs) / DAY_MS + 1 > MAX_RANGE_DAYS) {
		return null;
	}

	return { from, to, preset: null };
}

/** The range in the URL (`?range=90d` or `?from=&to=`), or the default (the last 90 days) when it is missing or invalid. */
export function resolveRange(params: URLSearchParams, today: string): DateRange {
	const preset = parsePreset(params.get("range"));
	if (preset !== null) {
		return presetRange(preset, today);
	}

	return parseCustom(params.get("from"), params.get("to")) ?? presetRange(DEFAULT_PRESET, today);
}

/** `params` with the range replaced by a rolling preset. */
export function withPreset(params: URLSearchParams, preset: RangePreset): URLSearchParams {
	const next = new URLSearchParams(params);
	next.delete("from");
	next.delete("to");
	next.set("range", `${preset}d`);
	return next;
}

/** `params` with the range replaced by explicit days. */
export function withCustomRange(params: URLSearchParams, from: string, to: string): URLSearchParams {
	const next = new URLSearchParams(params);
	next.delete("range");
	next.set("from", from);
	next.set("to", to);
	return next;
}

/**
 * The window of the same length L (inclusive days) one step back (`-1`) or forward (`1`) from `range`. A forward step
 * never passes `today`: it ends there and keeps L. A result that ends today with L equal to a preset is that preset.
 */
export function shiftRange(range: DateRange, direction: -1 | 1, today: string): DateRange {
	const length = ((toUtcMs(range.to) ?? 0) - (toUtcMs(range.from) ?? 0)) / DAY_MS + 1;
	const to = direction < 0 ? addDays(range.to, -length) : minDay(addDays(range.to, length), today);
	if (to === today && isPreset(length)) {
		return presetRange(length, today);
	}

	return { from: addDays(to, 1 - length), to, preset: null };
}

function minDay(a: string, b: string): string {
	return a < b ? a : b;
}

function maxDay(a: string, b: string): string {
	return a > b ? a : b;
}

/** The days after the user picks a new first day: `to` follows when it would end up before `from`, and never leaves the range longer than `MAX_RANGE_DAYS`. */
export function daysAfterFromChange(from: string, to: string): { from: string; to: string } {
	return { from, to: from > to ? from : minDay(to, addDays(from, MAX_RANGE_DAYS - 1)) };
}

/** The days after the user picks a new last day: `from` follows when it would end up after `to`, and never leaves the range longer than `MAX_RANGE_DAYS`. */
export function daysAfterToChange(from: string, to: string): { from: string; to: string } {
	return { from: to < from ? to : maxDay(from, addDays(to, 1 - MAX_RANGE_DAYS)), to };
}

/** The range part of a query string (`?range=30d`), or `""`; what a nav link carries to the next page. */
export function rangeSearch(search: string): string {
	const source = new URLSearchParams(search);
	const kept = new URLSearchParams();
	for (const key of RANGE_PARAMS) {
		const value = source.get(key);
		if (value !== null) {
			kept.set(key, value);
		}
	}

	const text = kept.toString();
	return text === "" ? "" : `?${text}`;
}
