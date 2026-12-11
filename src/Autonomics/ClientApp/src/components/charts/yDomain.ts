import type { ChartRange, ChartSeries } from "./types";

export type YDomain = readonly [number, number | "auto"];

const WHOLE_SPAN = 2;
const MAX_TICKS = 7;

/** Rounds away binary noise so `1.3` is not `1.3000000000000003` before it is rounded outward. */
function clean(value: number): number {
	return Number(value.toFixed(6));
}

/** The y domain and the ticks drawn in it; `ticks` is `undefined` when recharts picks them (bars, no data). */
export interface YScale {
	domain: YDomain;
	ticks: readonly number[] | undefined;
}

/** Multiples of the rounding unit (1 or 0.1) that fall in the domain, on 1, 2, 5, 10, 20, 50, ... times the unit, the finest that gives at most `MAX_TICKS`. */
function ticksOf(lo: number, hi: number, unit: number): number[] {
	const from = Math.round(lo / unit);
	const to = Math.round(hi / unit);
	for (let magnitude = 1; ; magnitude *= 10) {
		for (const factor of [1, 2, 5]) {
			const step = factor * magnitude;
			const first = Math.ceil(from / step);
			const last = Math.floor(to / step);
			if (last - first + 1 <= MAX_TICKS) {
				return Array.from({ length: last - first + 1 }, (_, index) => clean((first + index) * step * unit));
			}
		}
	}
}

/**
 * The y domain of a chart: bars keep zero (their length is the value); lines and points are fitted to the finite values of their series, padded by 5% of
 * the span (a constant series by 2% or one unit), rounded outward to whole numbers for a span of 2 or more and to one decimal below, never below zero for
 * non-negative data. Without values it is `[0, "auto"]`.
 */
export function yDomain(series: readonly ChartSeries[], rows: readonly Readonly<Record<string, unknown>>[]): YDomain {
	return yScale(series, rows).domain;
}

/** The domain of `yDomain` with its ticks: whole numbers when the data span is 2 or more or the unit has no decimals, one decimal below, thinned to at most 7 on the same grid; the finite ends of `ranges` count as data (bars ignore them). */
export function yScale(series: readonly ChartSeries[], rows: readonly Readonly<Record<string, unknown>>[], ranges: readonly ChartRange[] = [], decimals?: number): YScale {
	if (series.some((s) => s.kind === "bar")) {
		return { domain: [0, "auto"], ticks: undefined };
	}
	const keys = [...series.map((s) => s.key), ...ranges.flatMap((range) => [range.low, range.high])];
	const values = rows.flatMap((row) => keys.map((key) => row[key])).filter((value): value is number => typeof value === "number" && Number.isFinite(value));
	if (values.length === 0) {
		return { domain: [0, "auto"], ticks: undefined };
	}
	const min = Math.min(...values);
	const max = Math.max(...values);
	const span = max - min;
	const pad = span > 0 ? span * 0.05 : Math.max(Math.abs(max) * 0.02, 1);
	const whole = span >= WHOLE_SPAN || decimals === 0;
	const floor = (value: number) => (whole ? Math.floor(clean(value)) : Math.floor(clean(value) * 10 + 1e-9) / 10);
	const ceil = (value: number) => (whole ? Math.ceil(clean(value)) : Math.ceil(clean(value) * 10 - 1e-9) / 10);
	const lo = floor(min - pad);
	const low = min >= 0 ? Math.max(lo, 0) : lo;
	const high = ceil(max + pad);
	return { domain: [low, high], ticks: ticksOf(low, high, whole ? 1 : 0.1) };
}
