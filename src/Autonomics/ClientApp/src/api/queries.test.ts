import { describe, expect, it } from "vitest";
import { bodyQuery, bodyResources, queryKeys, runComparisonsQuery, strengthQuery, wellnessQuery } from "./queries";

describe("queries", () => {
	it("keys the run comparisons by resource and range", () => {
		expect(queryKeys.runComparisons("2026-08-14", "2026-11-18")).toEqual(["runs", "comparisons", "2026-08-14", "2026-11-18"]);
		expect(runComparisonsQuery("2026-08-14", "2026-11-18").queryKey).toEqual(["runs", "comparisons", "2026-08-14", "2026-11-18"]);
	});

	it("keys the strength progression by resource and range", () => {
		expect(queryKeys.strength("2026-08-14", "2026-11-18")).toEqual(["strength", "2026-08-14", "2026-11-18"]);
		expect(strengthQuery("2026-08-14", "2026-11-18").queryKey).toEqual(["strength", "2026-08-14", "2026-11-18"]);
	});

	it("keys wellness by range and family, and body under the resource a FitIndex upload invalidates", () => {
		expect(queryKeys.wellness("2026-08-14", "2026-11-18", "sleep")).toEqual(["wellness", "2026-08-14", "2026-11-18", "sleep"]);
		expect(wellnessQuery("2026-08-14", "2026-11-18", "sleep", ["sleepS"]).queryKey).toEqual(["wellness", "2026-08-14", "2026-11-18", "sleep"]);
		expect(bodyQuery("2026-08-14", "2026-11-18").queryKey).toEqual(["body", "2026-08-14", "2026-11-18"]);
		expect(bodyQuery("2026-08-14", "2026-11-18").queryKey[0]).toBe(bodyResources[0]);
	});
});
