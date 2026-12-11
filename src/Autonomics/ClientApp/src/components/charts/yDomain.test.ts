import { describe, expect, it } from "vitest";
import { yDomain, yScale } from "./yDomain";
import type { ChartSeries } from "./types";

const line = (key: string): ChartSeries => ({ key, label: key, color: 1, kind: "line" });
const bar = (key: string): ChartSeries => ({ key, label: key, color: 2, kind: "bar" });
const point = (key: string): ChartSeries => ({ key, label: key, color: 3, kind: "point" });

describe("yDomain", () => {
	it("fits points and a line to the data, rounded outward to whole numbers", () => {
		const rows = [
			{ date: "2026-08-10", vo2: 49.6, mean: 50.1 },
			{ date: "2026-08-11", vo2: 52.8, mean: 51.0 },
			{ date: "2026-08-12", vo2: null, mean: 51.5 },
		];

		expect(yDomain([point("vo2"), line("mean")], rows)).toEqual([49, 53]);
	});

	// passes-at-base: pins the local figures (88 values, 50.2..52.2) the deployed page must hug; the domain was already adaptive
	it("hugs the local VO2 max range of 50.2 to 52.2 with its rolling mean to [50, 53]", () => {
		const rows = [
			{ vo2: 50.2, mean: 51.0 },
			{ vo2: 52.2, mean: 51.4 },
			{ vo2: null, mean: 51.6 },
			{ vo2: 51.1, mean: 51.5 },
		];

		expect(yDomain([point("vo2"), line("mean")], rows)).toEqual([50, 53]);
	});

	it("takes every series into account, not only the first", () => {
		const rows = [
			{ vo2: 49.6, mean: 54 },
			{ vo2: 52.8, mean: 50 },
		];

		expect(yDomain([point("vo2"), line("mean")], rows)).toEqual([49, 55]);
		expect(yDomain([line("mean"), point("vo2")], rows)).toEqual([49, 55]);
	});

	it("pads a resting heart rate span to whole numbers", () => {
		const rows = [{ hr: 44 }, { hr: 52 }];

		expect(yDomain([line("hr")], rows)).toEqual([43, 53]);
	});

	it("gives a constant series a one-unit margin", () => {
		expect(yDomain([line("a")], [{ a: 50 }, { a: 50 }])).toEqual([49, 51]);
	});

	it("uses one decimal for a span under 2", () => {
		expect(yDomain([line("acwr")], [{ acwr: 0.82 }, { acwr: 1.31 }])).toEqual([0.7, 1.4]);
	});

	it("keeps zero for any bar series", () => {
		expect(yDomain([bar("steps")], [{ steps: 9000 }, { steps: 12000 }])).toEqual([0, "auto"]);
		expect(yDomain([bar("steps"), line("mean")], [{ steps: 9000, mean: 9500 }])).toEqual([0, "auto"]);
	});

	it("never goes below zero for non-negative data", () => {
		expect(yDomain([line("a")], [{ a: 0.2 }, { a: 5 }])).toEqual([0, 6]);
	});

	it("may go below zero when the data does", () => {
		expect(yDomain([line("a")], [{ a: -10 }, { a: 10 }])).toEqual([-11, 11]);
	});

	it("falls back to zero and auto without finite values", () => {
		expect(yDomain([line("a")], [{ a: null }, {}])).toEqual([0, "auto"]);
		expect(yDomain([line("a")], [])).toEqual([0, "auto"]);
	});

	it("ignores keys that are not series", () => {
		expect(
			yDomain(
				[line("a")],
				[
					{ a: 10, b: 1000 },
					{ a: 20, b: 2000 },
				],
			),
		).toEqual([9, 21]);
	});
});

describe("yScale", () => {
	const rows = (values: number[]) => values.map((v, i) => ({ date: `d${i}`, v }));

	it("ticks whole numbers for a span of 2 or more and 0.1 steps below", () => {
		expect(yScale([line("v")], rows([50.2, 52.2])).ticks).toEqual([50, 51, 52, 53]);
		expect(yScale([line("v")], rows([1.31, 1.72])).ticks).toEqual([1.2, 1.3, 1.4, 1.5, 1.6, 1.7, 1.8]);
	});

	it("thins a wide span to at most 7 whole ticks", () => {
		const ticks = yScale([line("v")], rows([40, 120])).ticks ?? [];

		expect(ticks.length).toBeLessThanOrEqual(7);
		expect(ticks.every(Number.isInteger)).toBe(true);
	});

	it("leaves the ticks to recharts for bars and no data", () => {
		expect(yScale([bar("v")], rows([1, 5])).ticks).toBeUndefined();
		expect(yScale([line("v")], []).ticks).toBeUndefined();
	});
});

describe("yScale ranges", () => {
	const rows = [
		{ v: 50, lo: 70, hi: 90 },
		{ v: 52, lo: null, hi: null },
	];
	const range = { key: "band", label: "Band", low: "lo", high: "hi", tone: "good" } as const;

	it("fits the finite ends of a range into the domain", () => {
		expect(yScale([line("v")], rows).domain).toEqual([49, 53]);
		expect(yScale([line("v")], rows, [range]).domain).toEqual([48, 92]);
	});

	it("fits a range when the series has no values", () => {
		expect(yScale([line("v")], [{ v: null, lo: 5, hi: 9 }], [range]).domain[0]).toBeLessThanOrEqual(5);
	});

	it("leaves a bar chart at zero whatever the ranges", () => {
		expect(yScale([bar("v")], rows, [range])).toEqual({ domain: [0, "auto"], ticks: undefined });
	});
});

describe("yScale decimals", () => {
	const rows = [{ v: 60.2 }, { v: 61.1 }];

	it("keeps whole ticks and a whole domain for a 0-decimal unit at a span under 2", () => {
		const scale = yScale([line("v")], rows, [], 0);

		expect(scale.domain).toEqual([60, 62]);
		expect(scale.ticks).toEqual([60, 61, 62]);
	});

	it("keeps the 0.1 grid under a span of 2 for a unit with decimals", () => {
		const scale = yScale([line("v")], rows, [], 1);

		expect(scale.ticks?.every((tick) => Math.abs(tick * 10 - Math.round(tick * 10)) < 1e-9)).toBe(true);
		expect(scale.ticks?.length).toBeGreaterThan(4);
	});
});

describe("yScale references", () => {
	it("counts reference values as data on a line chart", () => {
		const scale = yScale([line("v")], [{ v: 44 }, { v: 52 }], [], 0, [30, 70]);

		expect(scale.domain[0]).toBeLessThanOrEqual(30);
		expect(scale.domain[1]).toBeGreaterThanOrEqual(70);
	});

	it("keeps zero and reaches a reference above the tallest bar", () => {
		const scale = yScale([bar("v")], [{ v: 44 }, { v: 52 }], [], 0, [90]);

		expect(scale.domain).toEqual([0, 90]);
	});

	it("leaves a bar axis to recharts without references", () => {
		expect(yScale([bar("v")], [{ v: 44 }], [], 0, []).domain).toEqual([0, "auto"]);
	});
});
