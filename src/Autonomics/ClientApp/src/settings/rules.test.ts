import { describe, expect, it } from "vitest";
import { blankRule, matchRulePath, moveRule, ruleSummary, rulesPristine, toRuleDrafts, toRules } from "./rules";

describe("rules", () => {
	it("parses comma-separated type keys, blank numbers and the structured choice", () => {
		const result = toRules([{ ...blankRule(), name: " A ", typeKeys: " running, , trail_running ", minDistanceM: "5000", zone: "2", structuredWorkout: "unstructured", namePattern: "  " }]);

		expect(result).toEqual({ rules: [expect.objectContaining({ name: "A", typeKeys: ["running", "trail_running"], minDistanceM: 5000, maxDistanceM: null, zone: 2, structuredWorkout: false, namePattern: null })] });
	});

	it("rejects non-numbers and a fractional zone, keyed by rule", () => {
		const result = toRules([blankRule(), { ...blankRule(), minDurationS: "abc", zone: "2.5" }]);

		expect(result).toEqual({ errors: { "runClassification.rules[1].minDurationS": "Enter a number", "runClassification.rules[1].zone": "Enter a whole number" } });
	});

	it("moves within bounds only", () => {
		expect(moveRule([1, 2, 3], 2, -1)).toEqual([1, 3, 2]);
		expect(moveRule([1, 2, 3], 0, -1)).toEqual([1, 2, 3]);
		expect(moveRule([1, 2, 3], 2, 1)).toEqual([1, 2, 3]);
	});

	it("is pristine only when the drafts equal the loaded rules", () => {
		const loaded = [toRules([blankRule()]) as { rules: never[] }][0].rules;
		expect(rulesPristine(toRuleDrafts(loaded), loaded)).toBe(true);
		expect(rulesPristine([{ ...blankRule(), name: "x" }], loaded)).toBe(false);
	});

	it("matches a rule key case-insensitively and rejects a row that does not exist", () => {
		expect(matchRulePath("runClassification.rules[1].namepattern", 2)).toBe("runClassification.rules[1].namePattern");
		expect(matchRulePath("runClassification.rules[2].name", 2)).toBeNull();
		expect(matchRulePath("runClassification.rules[0].bogus", 2)).toBeNull();
	});
});

describe("ruleSummary", () => {
	it("summarises the criteria of a rule in one line", () => {
		const draft = { ...blankRule(), typeKeys: "running", minDistanceM: "15000", zone: "2", minZoneS: "600" };

		expect(ruleSummary(draft)).toBe("running, ≥ 15.0 km, Z2 ≥ 0h 10m");
	});

	it("calls a rule without criteria any run", () => {
		expect(ruleSummary(blankRule())).toBe("any run");
	});

	it("shows ranges, elevation, structure and the name pattern", () => {
		const draft = { ...blankRule(), minDistanceM: "10000", maxDistanceM: "21097.5", maxDurationS: "3600", minElevationGainMPerKm: "20", structuredWorkout: "structured" as const, namePattern: "^Hill" };

		expect(ruleSummary(draft)).toBe("any run, 10.0–21.1 km, ≤ 1h 00m, ≥ 20 m/km, structured, /^Hill/");
	});

	it("shows a half-typed number as typed", () => {
		expect(ruleSummary({ ...blankRule(), minDistanceM: "1e", minDurationS: "abc" })).toBe("any run, ≥ 1e km, ≥ abc");
	});
});
