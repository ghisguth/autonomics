import { afterEach, describe, expect, it, vi } from "vitest";
import { createQueryClient } from "../api/queries";
import { addDays, DEFAULT_PRESET, MAX_RANGE_DAYS, presetRange } from "../dateRange/range";
import { defaultPrefetchQueries, prefetchDefaults } from "./prefetchDefaults";

const today = "2026-12-18";

describe("prefetchDefaults", () => {
	afterEach(() => {
		vi.restoreAllMocks();
	});

	it("prefetches all 15 default-range query keys once when online", async () => {
		const fetchMock = vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response(JSON.stringify({})));
		const client = createQueryClient(false);
		const { from, to } = presetRange(DEFAULT_PRESET, today);
		const lookbackFrom = addDays(today, 1 - MAX_RANGE_DAYS);

		const queries = defaultPrefetchQueries(today);
		expect(queries.map((q) => q.queryKey)).toEqual([
			["throttle"],
			["throttle", "history", from, to],
			["day-tags", from, to],
			["wellness", from, to, "dashboard"],
			["summary", lookbackFrom, today],
			["summary", from, to],
			["weekly", from, to],
			["runs", "comparisons", from, to],
			["strength", from, to],
			["wellness", from, to, "vo2"],
			["body", from, to],
			["body", "goal", to],
			["hypotheses"],
			["settings"],
			["settings", "hr-zones"],
		]);

		await prefetchDefaults(client, today, true);

		expect(fetchMock).toHaveBeenCalledTimes(15);
		for (const q of queries) {
			expect(client.getQueryState(q.queryKey)?.status).toBe("success");
		}
	});

	it("skips prefetching when offline", async () => {
		const fetchMock = vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response(JSON.stringify({})));
		const client = createQueryClient(false);

		await prefetchDefaults(client, today, false);

		expect(fetchMock).not.toHaveBeenCalled();
	});
});
