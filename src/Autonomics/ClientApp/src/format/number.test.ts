import { describe, expect, it } from "vitest";
import { formatDecimal, formatMs } from "./number";

describe("number formatters", () => {
	it("keeps one decimal by default and rounds half away", () => {
		expect(formatDecimal(48.46)).toBe("48.5");
		expect(formatDecimal(61)).toBe("61.0");
		expect(formatDecimal(-0.04)).toBe("-0.0");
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
