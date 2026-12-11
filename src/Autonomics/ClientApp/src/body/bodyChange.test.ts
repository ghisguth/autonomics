import { describe, expect, it } from "vitest";
import { changeOver } from "./bodyChange";
import { emptyReading } from "./testFixtures";

const scale = (measuredLocal: string, weightKg: number | null) => ({ ...emptyReading("scale", measuredLocal), weightKg });

describe("changeOver", () => {
	it("compares the last reading with a value against the first one", () => {
		const result = changeOver([scale("2026-11-01 07:00:00", 80), scale("2026-11-05 07:00:00", 80.5), scale("2026-11-09 07:00:00", 79.5)], "weightKg");

		expect(result).toEqual({ latest: 79.5, latestDate: "2026-11-09", change: -0.5, startDate: "2026-11-01" });
	});

	it("skips leading and trailing readings without a value", () => {
		const result = changeOver([scale("2026-11-01 07:00:00", null), scale("2026-11-02 07:00:00", 80), scale("2026-11-04 07:00:00", 81), scale("2026-11-06 07:00:00", null)], "weightKg");

		expect(result).toEqual({ latest: 81, latestDate: "2026-11-04", change: 1, startDate: "2026-11-02" });
	});

	it("has no change for one reading", () => {
		expect(changeOver([scale("2026-11-02 07:00:00", null), scale("2026-11-04 07:00:00", 81)], "weightKg")).toEqual({ latest: 81, latestDate: "2026-11-04", change: null, startDate: "2026-11-04" });
	});

	it("is null without any value", () => {
		expect(changeOver([], "weightKg")).toBeNull();
		expect(changeOver([scale("2026-11-02 07:00:00", null)], "weightKg")).toBeNull();
	});
});
