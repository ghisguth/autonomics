import { describe, expect, it } from "vitest";
import { activityDetailQuery, activityResources, bodyGoalQuery, bodyQuery, bodyResources, dayTagResources, garminAuthQuery, hypothesesQuery, queryKeys, syncResources, runComparisonsQuery, strengthQuery, wellnessQuery } from "./queries";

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

	it("keys the body goal by its date under the resource a FitIndex upload invalidates", () => {
		expect(queryKeys.bodyGoal("2026-11-18")).toEqual(["body", "goal", "2026-11-18"]);
		expect(bodyGoalQuery("2026-11-18").queryKey).toEqual(["body", "goal", "2026-11-18"]);
		expect(bodyGoalQuery("2026-11-18").queryKey[0]).toBe(bodyResources[0]);
	});

	it("keys the day tags by range under the resource a tag write invalidates", () => {
		expect(queryKeys.dayTags("2026-08-14", "2026-11-18")).toEqual(["day-tags", "2026-08-14", "2026-11-18"]);
		expect(dayTagResources).toEqual(["day-tags", "throttle"]);
	});

	it("keys the activity detail under the activities resource", () => {
		expect(queryKeys.activity(7)).toEqual(["activities", 7]);
		expect(activityDetailQuery(7).queryKey).toEqual(["activities", 7]);
		expect(activityDetailQuery(7).enabled).toBe(true);
		expect(activityDetailQuery(null).enabled).toBe(false);
		expect(activityResources).toEqual(["summary", "weekly", "runs", "strength", "activities"]);
	});

	it("polls the Garmin connection state every minute under the garmin-auth resource, which a sync refreshes", () => {
		expect(garminAuthQuery().queryKey).toEqual(["garmin-auth"]);
		expect(garminAuthQuery().refetchInterval).toBe(60_000);
		expect(syncResources).toEqual(["throttle", "summary", "weekly", "runs", "strength", "wellness", "sync-runs", "garmin-auth", "activities", "hypotheses"]);
	});

	it("keys the hypotheses report without a range, under the resources a sync or an upload changes", () => {
		expect(queryKeys.hypotheses()).toEqual(["hypotheses"]);
		expect(hypothesesQuery().queryKey).toEqual(["hypotheses"]);
		expect(bodyResources).toContain("hypotheses");
		expect(syncResources).toContain("hypotheses");
	});
});
