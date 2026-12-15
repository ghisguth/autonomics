import { describe, expect, it } from "vitest";
import { TEST_TIME_ZONE } from "../test/timeZone";
import { addDays, currentDay, isPickableDay, presetRange, rangeSearch, resolveRange, todayIn, withCustomRange, withPreset, daysAfterFromChange, daysAfterToChange, shiftRange } from "./range";

const now = new Date("2026-12-09T20:00:00Z");
const defaultRange = { from: "2026-09-11", to: "2026-12-09", preset: 90 };

function resolve(search: string, at: Date = now) {
	return resolveRange(new URLSearchParams(search), todayIn(at, TEST_TIME_ZONE));
}

describe("todayIn", () => {
	it("is the Pacific day, not the UTC day", () => {
		expect(todayIn(new Date("2026-12-09T03:00:00Z"), TEST_TIME_ZONE)).toBe("2026-12-08");
		expect(todayIn(new Date("2026-12-09T08:30:00Z"), TEST_TIME_ZONE)).toBe("2026-12-09");
	});

	it("follows daylight-saving time", () => {
		expect(todayIn(new Date("2026-07-01T06:59:00Z"), TEST_TIME_ZONE)).toBe("2026-06-30");
		expect(todayIn(new Date("2026-07-01T07:00:00Z"), TEST_TIME_ZONE)).toBe("2026-07-01");
	});
});

describe("todayIn in another zone", () => {
	it("is the Berlin day at 2026-12-09T23:30:00Z, a day after Los Angeles", () => {
		const instant = new Date("2026-12-09T23:30:00Z");

		expect(todayIn(instant, "Europe/Berlin")).toBe("2026-12-10");
		expect(todayIn(instant, TEST_TIME_ZONE)).toBe("2026-12-09");
	});
});

describe("currentDay", () => {
	it("is the server's day when it is the day after home", () => {
		expect(currentDay("2026-12-15", "2026-12-16")).toBe("2026-12-16");
		expect(currentDay("2026-12-31", "2027-01-01")).toBe("2027-01-01");
	});

	it("is home for every other server day", () => {
		expect(currentDay("2026-12-15", "2026-12-15")).toBe("2026-12-15");
		expect(currentDay("2026-12-15", "2026-12-14")).toBe("2026-12-15");
		expect(currentDay("2026-12-15", "2026-12-17")).toBe("2026-12-15");
		expect(currentDay("2026-12-15", null)).toBe("2026-12-15");
	});
});

describe("addDays", () => {
	it("steps calendar days across a daylight-saving change and a month end", () => {
		expect(addDays("2026-03-08", 1)).toBe("2026-03-09");
		expect(addDays("2026-03-01", -1)).toBe("2026-02-28");
		expect(addDays("2024-03-01", -1)).toBe("2024-02-29");
	});

	it("rejects text that is not a date", () => {
		expect(() => addDays("2026-02-30", 1)).toThrow(RangeError);
	});
});

describe("isPickableDay", () => {
	const today = "2026-12-09";

	it("accepts whole days from MIN_DAY through today", () => {
		expect(isPickableDay("2026-12-09", today)).toBe(true);
		expect(isPickableDay("2000-01-01", today)).toBe(true);
		expect(isPickableDay("2017-06-21", today)).toBe(true);
	});

	it.each(["", "0002-06-01", "0202-06-01", "1999-12-31", "2026-12-10", "2026-02-30", "20261-06-01"])("refuses %s", (day) => {
		expect(isPickableDay(day, today)).toBe(false);
	});
});

describe("resolveRange", () => {
	it("resolves 30d on 2026-03-10 across the daylight-saving change", () => {
		const range = resolve("range=30d", new Date("2026-03-10T20:00:00Z"));

		expect(range).toEqual({ from: "2026-02-09", to: "2026-03-10", preset: 30 });
	});

	it("defaults to the last 90 days ending on the day in the given zone", () => {
		const instant = new Date("2026-12-09T23:30:00Z");

		expect(resolveRange(new URLSearchParams(""), todayIn(instant, "Europe/Berlin"))).toEqual({ from: "2026-09-12", to: "2026-12-10", preset: 90 });
	});

	it("defaults to the last 90 days in Pacific days", () => {
		expect(resolve("")).toEqual(defaultRange);
	});

	it("falls back to the default for an unknown preset", () => {
		expect(resolve("range=7d")).toEqual(defaultRange);
		expect(resolve("range=banana")).toEqual(defaultRange);
	});

	it("round-trips an explicit range", () => {
		expect(resolve("from=2026-08-14&to=2026-11-18")).toEqual({ from: "2026-08-14", to: "2026-11-18", preset: null });
	});

	it.each(["from=2026-13-01&to=2026-11-18", "from=2026-02-30&to=2026-03-10", "from=yesterday&to=2026-11-18", "from=2026-08-14", "to=2026-11-18", "from=2026-11-19&to=2026-11-18"])("falls back to the default for %s", (search) => {
		expect(resolve(search)).toEqual(defaultRange);
	});

	it("refuses a range the API would refuse", () => {
		expect(resolve("from=2010-01-01&to=2026-11-18")).toEqual(defaultRange);
		expect(resolve("from=2016-11-18&to=2026-11-18").preset).toBeNull();
	});

	it("lets a valid preset win over dates", () => {
		expect(resolve("range=30d&from=2026-08-14&to=2026-11-18").preset).toBe(30);
	});
});

describe("range URL helpers", () => {
	it("builds a preset range inclusive of today", () => {
		expect(presetRange(30, "2026-03-10")).toEqual({ from: "2026-02-09", to: "2026-03-10", preset: 30 });
	});

	it("switches between preset and custom without touching other parameters", () => {
		const custom = withCustomRange(new URLSearchParams("range=30d&tab=a"), "2026-01-01", "2026-02-01");
		expect(custom.toString()).toBe("tab=a&from=2026-01-01&to=2026-02-01");
		expect(withPreset(custom, 60).toString()).toBe("tab=a&range=60d");
	});

	it("carries only the range parameters to the next page", () => {
		expect(rangeSearch("?tab=a&range=30d")).toBe("?range=30d");
		expect(rangeSearch("?from=2026-01-01&to=2026-02-01&tab=a")).toBe("?from=2026-01-01&to=2026-02-01");
		expect(rangeSearch("?tab=a")).toBe("");
		expect(rangeSearch("")).toBe("");
	});
});

describe("daysAfterFromChange and daysAfterToChange", () => {
	it("keeps the range within MAX_RANGE_DAYS by moving the other end", () => {
		expect(daysAfterFromChange("2010-01-01", "2026-11-18")).toEqual({ from: "2010-01-01", to: "2020-01-08" });
		expect(daysAfterToChange("2000-01-01", "2026-11-18")).toEqual({ from: "2016-11-11", to: "2026-11-18" });
	});

	it("moves To along when From passes it, and From when To passes it", () => {
		expect(daysAfterFromChange("2026-12-01", "2026-11-18")).toEqual({ from: "2026-12-01", to: "2026-12-01" });
		expect(daysAfterFromChange("2026-08-14", "2026-11-18")).toEqual({ from: "2026-08-14", to: "2026-11-18" });
		expect(daysAfterToChange("2026-08-14", "2026-07-01")).toEqual({ from: "2026-07-01", to: "2026-07-01" });
		expect(daysAfterToChange("2026-08-14", "2026-11-18")).toEqual({ from: "2026-08-14", to: "2026-11-18" });
	});
});

describe("shiftRange", () => {
	const today = "2026-12-09";

	it("steps a preset back by its length into a custom range", () => {
		expect(shiftRange(presetRange(90, today), -1, today)).toEqual({ from: "2026-06-13", to: "2026-09-10", preset: null });
		expect(shiftRange(presetRange(30, today), -1, today)).toEqual({ from: "2026-10-11", to: "2026-11-09", preset: null });
	});

	it("returns to the preset when stepping forward ends today with a preset length", () => {
		const back = shiftRange(presetRange(90, today), -1, today);

		expect(shiftRange(back, 1, today)).toEqual(presetRange(90, today));
	});

	it("clamps a forward step at today and keeps the length", () => {
		const range = { from: "2026-11-20", to: "2026-12-05", preset: null };

		expect(shiftRange(range, 1, today)).toEqual({ from: "2026-11-24", to: today, preset: null });
	});

	it("a forward step ends today as a preset when the length is one", () => {
		expect(shiftRange({ from: "2026-11-09", to: "2026-11-09", preset: null }, 1, today)).toEqual({ from: "2026-11-10", to: "2026-11-10", preset: null });
		expect(shiftRange({ from: "2026-10-11", to: "2026-11-09", preset: null }, 1, today)).toEqual(presetRange(30, today));
	});

	it("steps across a month end and a daylight-saving day by calendar days", () => {
		expect(shiftRange({ from: "2026-03-01", to: "2026-03-31", preset: null }, -1, today)).toEqual({ from: "2026-01-29", to: "2026-02-28", preset: null });
		expect(shiftRange({ from: "2026-03-08", to: "2026-03-09", preset: null }, -1, today)).toEqual({ from: "2026-03-06", to: "2026-03-07", preset: null });
		expect(shiftRange({ from: "2026-11-01", to: "2026-11-02", preset: null }, 1, today)).toEqual({ from: "2026-11-03", to: "2026-11-04", preset: null });
	});
});
