import { describe, expect, it } from "vitest";
import { formatDecimal, formatKg, formatKm, formatMs, formatPValue, formatSigned, formatSignedKg, formatWhole, plural } from "./number";

describe("number formatters", () => {
	it("keeps one decimal by default and rounds half away", () => {
		expect(formatDecimal(48.46)).toBe("48.5");
		expect(formatDecimal(61)).toBe("61.0");
		expect(formatDecimal(-0.04)).toBe("-0.0");
	});

	it("prints a p value like the POC: below 0.0001 as <0.0001, else four decimals", () => {
		expect(formatPValue(5e-7)).toBe("<0.0001");
		expect(formatPValue(0.0001)).toBe("0.0001");
		expect(formatPValue(0.6766474974628789)).toBe("0.6766");
		expect(formatPValue(0.09999)).toBe("0.1000");
	});

	it("takes the digits", () => {
		expect(formatDecimal(1.005, 0)).toBe("1");
		expect(formatDecimal(2.5, 2)).toBe("2.50");
	});

	it("shows milliseconds with their unit", () => {
		expect(formatMs(48.46)).toBe("48.5 ms");
		expect(formatMs(61)).toBe("61.0 ms");
	});
});

describe("summary formatters", () => {
	it("shows kilometres with one decimal and the unit", () => {
		expect(formatKm(0)).toBe("0.0 km");
		expect(formatKm(12.34)).toBe("12.3 km");
	});

	it("signs a change, with a plain minus", () => {
		expect(formatSigned(0.44)).toBe("+0.4");
		expect(formatSigned(-1.25)).toBe("-1.3");
		expect(formatSigned(0)).toBe("0.0");
		expect(formatSigned(2, 0)).toBe("+2");
	});

	it("rounds to a whole number", () => {
		expect(formatWhole(61.4)).toBe("61");
		expect(formatWhole(61.5)).toBe("62");
		expect(formatWhole(0)).toBe("0");
	});

	it("names a count in the singular only for one", () => {
		expect(plural(1, "run", "runs")).toBe("1 run");
		expect(plural(0, "run", "runs")).toBe("0 runs");
		expect(plural(3, "session", "sessions")).toBe("3 sessions");
	});

	it("signs a change after rounding, so a near-zero change carries no sign", () => {
		expect(formatSigned(-0.04)).toBe("0.0");
		expect(formatSigned(0.04)).toBe("0.0");
		expect(formatSigned(-0.04, 2)).toBe("-0.04");
		expect(formatSigned(-6.94)).toBe("-6.9");
		expect(formatSigned(2)).toBe("+2.0");
	});

	it("shows kilometres with their unit and the digits asked for", () => {
		expect(formatKm(12.34)).toBe("12.3 km");
		expect(formatKm(8.04, 2)).toBe("8.04 km");
	});
});

describe("weight formatters", () => {
	it("groups thousands and keeps one decimal with the unit", () => {
		expect(formatKg(267)).toBe("267.0 kg");
		expect(formatKg(247_128.1)).toBe("247,128.1 kg");
		expect(formatKg(0)).toBe("0.0 kg");
	});

	it("signs a weight change and never shows a negative zero", () => {
		expect(formatSignedKg(4.7)).toBe("+4.7 kg");
		expect(formatSignedKg(-2)).toBe("-2.0 kg");
		expect(formatSignedKg(0)).toBe("0.0 kg");
		expect(formatSignedKg(-0.04)).toBe("0.0 kg");
	});
});
