import { describe, expect, it } from "vitest";
import { weeklyCharts } from "./weeklyCharts";
import { weeks } from "./testFixtures";

describe("weeklyCharts partial weeks", () => {
	it("marks the clipped first week of both charts and leaves full weeks unmarked", () => {
		for (const chart of weeklyCharts(weeks)) {
			expect(chart.data.map((point) => point.partial)).toEqual(["clipped Aug 14–16 · 3d", undefined, undefined]);
		}
	});

	it("steps the charts one week", () => {
		expect(weeklyCharts(weeks).map((chart) => chart.stepDays)).toEqual([7, 7]);
	});

	it("gives a seven-day week no mark", () => {
		const [full] = weeklyCharts([{ ...weeks[0], days: 7 }]);

		expect("partial" in full.data[0]).toBe(false);
	});
});
