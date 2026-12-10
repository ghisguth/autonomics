import { describe, expect, it } from "vitest";
import { dayNumber, dayString } from "./calendar";

describe("calendar", () => {
	it.each(["2026-03-07", "2026-03-08", "2026-03-09", "2026-10-31", "2026-11-01", "2026-11-02", "2026-12-31", "2027-01-01"])("round-trips %s", (day) => {
		expect(dayString(dayNumber(day))).toBe(day);
	});

	it.each([
		["2026-03-07", "2026-03-08"],
		["2026-03-08", "2026-03-09"],
		["2026-11-01", "2026-11-02"],
		["2026-12-31", "2027-01-01"],
	])("counts %s and %s one day apart", (a, b) => {
		expect(dayNumber(b) - dayNumber(a)).toBe(1);
	});
});
