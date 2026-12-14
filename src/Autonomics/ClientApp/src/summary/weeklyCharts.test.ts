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

	it("plots total load on the Training chart", () => {
		const [training] = weeklyCharts(weeks);
		expect(training.series.map((s) => s.key)).toEqual(["totalLoad"]);
		expect(training.unit).toBe("load");
		expect(training.data.map((point) => point.values.totalLoad)).toEqual([310.5, 600, 0]);
	});

	it("notes the faded bars on Training only when a week is partial", () => {
		const [training, recovery] = weeklyCharts(weeks);
		expect(training.note).toBe("Faded bars are partial weeks");
		expect(recovery.note).toBeUndefined();

		const [full] = weeklyCharts([{ ...weeks[0], days: 7 }]);
		expect(full.note).toBeUndefined();
	});
});
