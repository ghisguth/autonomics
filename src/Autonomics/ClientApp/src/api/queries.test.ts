import { describe, expect, it } from "vitest";
import { queryKeys, runComparisonsQuery } from "./queries";

describe("queries", () => {
	it("keys the run comparisons by resource and range", () => {
		expect(queryKeys.runComparisons("2026-08-14", "2026-11-18")).toEqual(["runs", "comparisons", "2026-08-14", "2026-11-18"]);
		expect(runComparisonsQuery("2026-08-14", "2026-11-18").queryKey).toEqual(["runs", "comparisons", "2026-08-14", "2026-11-18"]);
	});
});
