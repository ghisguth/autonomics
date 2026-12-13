import { describe, expect, it } from "vitest";
import { loadCategories } from "./loadCategories";

describe("loadCategories", () => {
	it("keeps Garmin Connect's order and colours", () => {
		expect(loadCategories.map((c) => [c.label, c.fill, c.color])).toEqual([
			["Anaerobic", "bg-chart-4", 4],
			["High aerobic", "bg-chart-3", 3],
			["Low aerobic", "bg-chart-2", 2],
		]);
	});
});
