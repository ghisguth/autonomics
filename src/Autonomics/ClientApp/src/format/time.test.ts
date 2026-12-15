import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { TEST_TIME_ZONE } from "../test/timeZone";
import { formatAge, formatClock, formatDayRange, formatDayYear, formatDurationCompact, formatDurationHm, formatInstant, formatLocalDay, formatMonthDay, formatPace, formatShortAge, formatShortDay, formatSignedDuration } from "./time";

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

describe("formatShortAge", () => {
	it.each([
		["2026-12-09T14:00:00Z", "now"],
		["2026-12-09T13:59:01Z", "now"],
		["2026-12-09T13:18:00Z", "42m"],
		["2026-12-09T09:00:00Z", "5h"],
		["2026-12-06T14:00:00Z", "3d"],
		["2026-12-09T15:00:00Z", "now"],
		["2027-01-01T00:00:00Z", "now"],
	])("%s is %s", (instant, expected) => {
		expect(formatShortAge(instant, now)).toBe(expected);
	});
});

describe("formatInstant", () => {
	it("prints the Pacific wall clock with its zone", () => {
		expect(formatInstant("2026-12-09T12:00:00Z", TEST_TIME_ZONE)).toBe("2026-12-09 04:00 PST");
		expect(formatInstant("2026-07-01T12:00:00Z", TEST_TIME_ZONE)).toBe("2026-07-01 05:00 PDT");
	});

	it("prints the wall clock of the given zone", () => {
		expect(formatInstant("2026-12-09T12:00:00Z", "Europe/Berlin")).toBe("2026-12-09 13:00 GMT+1");
	});

	it("never prints hour 24", () => {
		expect(formatInstant("2026-12-09T08:05:00Z", TEST_TIME_ZONE)).toBe("2026-12-09 00:05 PST");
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

	it("shows seconds as compact hours and minutes without empty parts", () => {
		expect(formatDurationCompact(18_000)).toBe("5h");
		expect(formatDurationCompact(5_400)).toBe("1h 30m");
		expect(formatDurationCompact(1_860)).toBe("31m");
		expect(formatDurationCompact(0)).toBe("0m");
	});

	it("shows a duration difference with an explicit sign", () => {
		expect(formatSignedDuration(5_400)).toBe("+1h 30m");
		expect(formatSignedDuration(1_860)).toBe("+31m");
		expect(formatSignedDuration(-2_700)).toBe("-45m");
		expect(formatSignedDuration(-7_200)).toBe("-2h");
		expect(formatSignedDuration(20)).toBe("0m");
	});

	it("labels a column day as month-day from its parts", () => {
		expect(formatMonthDay("2026-08-04")).toBe("08-04");
		expect(formatMonthDay("2026-12-31")).toBe("12-31");
	});

	it("labels a day from its parts", () => {
		expect(formatShortDay("2026-08-14")).toBe("Aug 14");
		expect(formatDayYear("2027-03-07")).toBe("Mar 7, 2027");
	});

	it("labels a range within a month, across months and across years", () => {
		expect(formatDayRange("2026-08-14", "2026-08-16")).toBe("Aug 14–16");
		expect(formatDayRange("2026-08-14", "2026-08-14")).toBe("Aug 14");
		expect(formatDayRange("2026-08-30", "2026-09-05")).toBe("Aug 30 – Sep 5");
		expect(formatDayRange("2026-12-28", "2027-01-03")).toBe("Dec 28, 2026 – Jan 3, 2027");
	});
});

describe("formatClock", () => {
	it.each([
		[271.6, "4:32"],
		[59.6, "1:00"],
		[59.4, "0:59"],
		[0, "0:00"],
		[605, "10:05"],
		[3599.6, "1:00:00"],
		[3725, "1:02:05"],
	])("%s s is %s", (seconds, expected) => {
		expect(formatClock(seconds)).toBe(expected);
	});
});

describe("formatPace", () => {
	it("prints minutes and seconds per kilometre", () => {
		expect(formatPace(331)).toBe("5:31/km");
		expect(formatPace(299.6)).toBe("5:00/km");
	});
});
