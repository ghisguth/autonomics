import { dayNumber } from "./calendar";
import type { ChartBand } from "./types";

/** The drawing space: the SVG stretches over its width (`preserveAspectRatio="none"`), so x is a share of 100. */
export const SPARKLINE_WIDTH = 100;
export const SPARKLINE_HEIGHT = 40;
/** The share of the value span added above and below, so a stroke never touches the edge. */
const PADDING = 0.1;

/** One day of a sparkline: its value, and optionally the low and high of a per-day range (`null` is a day without it). */
export interface SparklinePoint {
	readonly date: string;
	readonly value: number | null;
	readonly low?: number | null;
	readonly high?: number | null;
}

export interface SparklineBand {
	readonly x: number;
	readonly width: number;
	readonly tone: ChartBand["tone"];
}

export interface SparklineGeometry {
	/** The line as `M x y L x y` segments, one per run of consecutive days; `""` when no day has a value. */
	readonly path: string;
	/** One closed polygon per run of consecutive days that have both ends of the range. */
	readonly ranges: readonly string[];
	readonly bands: readonly SparklineBand[];
	/** The y domain, over the values and the range ends; `null` when nothing is drawn. */
	readonly domain: readonly [number, number] | null;
}

function trim(value: number): string {
	return String(Math.round(value * 100) / 100);
}

/** A run of consecutive days, each as its slot index and its numbers. */
function runsOf<T extends { readonly index: number }>(items: readonly T[]): T[][] {
	const runs: T[][] = [];
	for (const item of items) {
		const last = runs[runs.length - 1];
		if (last !== undefined && last[last.length - 1].index === item.index - 1) {
			last.push(item);
		} else {
			runs.push([item]);
		}
	}

	return runs;
}

/**
 * The geometry of a sparkline over the calendar days `from` to `to`: x is the day's slot in the window (a missing day is a gap, never joined), y spans the values and the range ends
 * with a little padding. Pure: the same days always give the same drawing.
 */
export function sparklineGeometry(window: { readonly from: string; readonly to: string }, points: readonly SparklinePoint[], bands: readonly ChartBand[]): SparklineGeometry {
	const first = dayNumber(window.from);
	const count = dayNumber(window.to) - first + 1;
	const slot = SPARKLINE_WIDTH / count;
	const days = points
		.map((point) => ({ point, index: dayNumber(point.date) - first }))
		.filter(({ index }) => index >= 0 && index < count)
		.sort((a, b) => a.index - b.index);
	const valued = days.filter(({ point }) => point.value !== null);
	if (valued.length === 0) {
		return { path: "", ranges: [], bands: [], domain: null };
	}

	const numbers = days.flatMap(({ point }) => [point.value, point.low, point.high]).filter((value): value is number => typeof value === "number");
	const low = Math.min(...numbers);
	const high = Math.max(...numbers);
	const pad = high === low ? 1 : (high - low) * PADDING;
	const domain: readonly [number, number] = [low - pad, high + pad];
	const x = (index: number) => (index + 0.5) * slot;
	const y = (value: number) => SPARKLINE_HEIGHT - ((value - domain[0]) / (domain[1] - domain[0])) * SPARKLINE_HEIGHT;

	const path = runsOf(valued)
		.map((run) =>
			run.length === 1
				? `M${trim(x(run[0].index))} ${trim(y(run[0].point.value ?? 0))} L${trim(x(run[0].index))} ${trim(y(run[0].point.value ?? 0))}`
				: run.map((day, i) => `${i === 0 ? "M" : "L"}${trim(x(day.index))} ${trim(y(day.point.value ?? 0))}`).join(" "),
		)
		.join(" ");

	const ended = days.filter(({ point }) => typeof point.low === "number" && typeof point.high === "number");
	const ranges = runsOf(ended).map((run) => {
		// A lone day is one slot wide; a longer run goes from the centre of its first day to the centre of its last.
		const columns =
			run.length === 1
				? [
						{ at: x(run[0].index) - slot / 2, day: run[0] },
						{ at: x(run[0].index) + slot / 2, day: run[0] },
					]
				: run.map((day) => ({ at: x(day.index), day }));
		const lowEdge = columns.map(({ at, day }) => `${trim(at)} ${trim(y(day.point.low ?? 0))}`);
		const highEdge = columns.map(({ at, day }) => `${trim(at)} ${trim(y(day.point.high ?? 0))}`).reverse();
		return `M${lowEdge.join(" L")} L${highEdge.join(" L")} Z`;
	});

	const shaded = bands.flatMap((band) => {
		const start = Math.max(dayNumber(band.from) - first, 0);
		const end = Math.min(dayNumber(band.to) - first, count - 1);
		return start > end ? [] : [{ x: Math.round(start * slot * 100) / 100, width: Math.round((end - start + 1) * slot * 100) / 100, tone: band.tone }];
	});

	return { path, ranges, bands: shaded, domain };
}
