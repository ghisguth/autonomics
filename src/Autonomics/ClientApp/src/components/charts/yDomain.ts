import type { ChartSeries } from "./types";

export type YDomain = readonly [number, number | "auto"];

const WHOLE_SPAN = 2;

/** Rounds away binary noise so `1.3` is not `1.3000000000000003` before it is rounded outward. */
function clean(value: number): number {
	return Number(value.toFixed(6));
}

/**
 * The y domain of a chart: bars keep zero (their length is the value); lines and points are fitted to the finite values of their series, padded by 5% of
 * the span (a constant series by 2% or one unit), rounded outward to whole numbers for a span of 2 or more and to one decimal below, never below zero for
 * non-negative data. Without values it is `[0, "auto"]`.
 */
export function yDomain(series: readonly ChartSeries[], rows: readonly Readonly<Record<string, unknown>>[]): YDomain {
	if (series.some((s) => s.kind === "bar")) {
		return [0, "auto"];
	}
	const values = rows.flatMap((row) => series.map((s) => row[s.key])).filter((value): value is number => typeof value === "number" && Number.isFinite(value));
	if (values.length === 0) {
		return [0, "auto"];
	}
	const min = Math.min(...values);
	const max = Math.max(...values);
	const span = max - min;
	const pad = span > 0 ? span * 0.05 : Math.max(Math.abs(max) * 0.02, 1);
	const whole = span >= WHOLE_SPAN;
	const floor = (value: number) => (whole ? Math.floor(clean(value)) : Math.floor(clean(value) * 10 + 1e-9) / 10);
	const ceil = (value: number) => (whole ? Math.ceil(clean(value)) : Math.ceil(clean(value) * 10 - 1e-9) / 10);
	const lo = floor(min - pad);
	return [min >= 0 ? Math.max(lo, 0) : lo, ceil(max + pad)];
}
