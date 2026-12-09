import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { formatAge, formatDayRange, formatDurationHm, formatInstant, formatLocalDay, formatShortDay } from "./time";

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
	beforeEach(() => {
		vi.stubEnv("TZ", "America/Los_Angeles");
	});
	afterEach(() => {
		vi.unstubAllEnvs();
	});

	it("names the calendar day itself, not the previous one in a zone behind UTC", () => {
		expect(new Date("2026-10-15").getDate()).toBe(14);
		expect(formatLocalDay("2026-10-15")).toBe("Thu, Oct 15");
		expect(formatLocalDay("2026-01-01")).toBe("Thu, Jan 1");
		expect(formatLocalDay("2026-12-31")).toBe("Thu, Dec 31");
	});
});

describe("duration and day labels", () => {
	it("shows seconds as hours and zero-padded minutes", () => {
		expect(formatDurationHm(154_800)).toBe("43h 00m");
		expect(formatDurationHm(3_660)).toBe("1h 01m");
		expect(formatDurationHm(0)).toBe("0h 00m");
		expect(formatDurationHm(3_599)).toBe("0h 59m");
	});

	it("labels a day from its parts", () => {
		expect(formatShortDay("2026-08-14")).toBe("Aug 14");
	});

	it("labels a range within a month, across months and across years", () => {
		expect(formatDayRange("2026-08-14", "2026-08-16")).toBe("Aug 14–16");
		expect(formatDayRange("2026-08-14", "2026-08-14")).toBe("Aug 14");
		expect(formatDayRange("2026-08-30", "2026-09-05")).toBe("Aug 30 – Sep 5");
		expect(formatDayRange("2026-12-28", "2027-01-03")).toBe("Dec 28, 2026 – Jan 3, 2027");
	});
});
