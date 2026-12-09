import { afterEach, beforeEach, describe, expect, it } from "vitest";
import { formatAge, formatInstant, formatLocalDay } from "./time";

const now = new Date("2026-12-09T14:00:00Z");

describe("formatAge", () => {
	it.each([
		["2026-12-09T13:59:30Z", "just now"],
		["2026-12-09T13:55:00Z", "5 min ago"],
		["2026-12-09T12:00:00Z", "2 h ago"],
		["2026-12-09T12:59:00Z", "1 h ago"],
		["2026-12-06T14:00:00Z", "3 d ago"],
		["2026-12-09T15:00:00Z", "just now"],
	])("%s is %s", (instant, expected) => {
		expect(formatAge(instant, now)).toBe(expected);
	});
});

describe("formatInstant", () => {
	it("prints the Pacific wall clock with its zone", () => {
		expect(formatInstant("2026-12-09T12:00:00Z")).toBe("2026-12-09 04:00 PST");
		expect(formatInstant("2026-07-01T12:00:00Z")).toBe("2026-07-01 05:00 PDT");
	});

	it("never prints hour 24", () => {
		expect(formatInstant("2026-12-09T08:05:00Z")).toBe("2026-12-09 00:05 PST");
	});
});

describe("formatLocalDay", () => {
	const zone = process.env.TZ;
	beforeEach(() => {
		process.env.TZ = "America/Los_Angeles";
	});
	afterEach(() => {
		if (zone === undefined) {
			delete process.env.TZ;
		} else {
			process.env.TZ = zone;
		}
	});

	it("names the calendar day itself, not the previous one in a zone behind UTC", () => {
		expect(formatLocalDay("2026-10-15")).toBe("Thu, Oct 15");
		expect(formatLocalDay("2026-01-01")).toBe("Thu, Jan 1");
		expect(formatLocalDay("2026-12-31")).toBe("Thu, Dec 31");
	});
});
