import { QueryClient, queryOptions } from "@tanstack/react-query";
import {
	fetchActivityDetail,
	fetchBody,
	fetchBodyGoal,
	fetchBodyLast,
	fetchDayTags,
	fetchGarminAuthStatus,
	fetchHrZoneProfiles,
	fetchHypotheses,
	fetchRunComparisons,
	fetchSettings,
	fetchStatus,
	fetchStrength,
	fetchSummary,
	fetchSyncRuns,
	fetchThrottle,
	fetchThrottleHistory,
	fetchWeekly,
	fetchWellness,
} from "./client";
import type { FitIndexKind } from "./types";

/** Query keys are `[resource, ...params]`, so a resource is invalidated by its first element. */
export const queryKeys = {
	status: () => ["status"] as const,
	syncRuns: (limit: number) => ["sync-runs", limit] as const,
	garminAuth: () => ["garmin-auth"] as const,
	settings: () => ["settings"] as const,
	hrZones: () => ["settings", "hr-zones"] as const,
	throttle: () => ["throttle"] as const,
	throttleHistory: (from: string, to: string) => ["throttle", "history", from, to] as const,
	dayTags: (from: string, to: string) => ["day-tags", from, to] as const,
	summary: (from: string, to: string) => ["summary", from, to] as const,
	weekly: (from: string, to: string) => ["weekly", from, to] as const,
	runComparisons: (from: string, to: string) => ["runs", "comparisons", from, to] as const,
	strength: (from: string, to: string) => ["strength", from, to] as const,
	activity: (activityId: number) => ["activities", activityId] as const,
	wellness: (from: string, to: string, family: string) => ["wellness", from, to, family] as const,
	body: (from: string, to: string) => ["body", from, to] as const,
	bodyLast: (kind: FitIndexKind) => ["body", "last", kind] as const,
	bodyGoal: (date: string) => ["body", "goal", date] as const,
	bodyGoals: () => ["body", "goal"] as const,
	hypotheses: () => ["hypotheses"] as const,
};

/** Resources that a FitIndex upload changes. */
export const bodyResources = ["body", "weekly", "summary", "hypotheses"] as const;

/** Resources that read activity projections. */
export const activityResources = ["summary", "weekly", "runs", "strength", "activities"] as const;

/** Invalidates every query that reads the activity projections; a stored write calls it once the server's reprocess finished. */
export async function invalidateActivityQueries(queryClient: QueryClient): Promise<void> {
	await Promise.all(activityResources.map((resource) => queryClient.invalidateQueries({ queryKey: [resource] })));
}

/** Resources that a day-tag write changes: the tags, and the throttle whose baseline can leave tagged days out. */
export const dayTagResources = ["day-tags", "throttle"] as const;

/** Everything a finished sync can have changed, plus the run list and the Garmin connection. */
export const syncResources = ["throttle", "summary", "weekly", "runs", "strength", "wellness", "sync-runs", "garmin-auth", "activities", "hypotheses"] as const;

/** How often the Garmin connection state is re-read (ms). */
export const GARMIN_AUTH_REFETCH_MS = 60_000;

/** How often the status bar re-reads `GET /api/status` for the next scheduled sync (ms). */
export const STATUS_REFETCH_MS = 60_000;

export const statusQuery = () => queryOptions({ queryKey: queryKeys.status(), queryFn: ({ signal }) => fetchStatus(signal) });

export const syncRunsQuery = (limit: number) => queryOptions({ queryKey: queryKeys.syncRuns(limit), queryFn: ({ signal }) => fetchSyncRuns(limit, signal) });

export const garminAuthQuery = () => queryOptions({ queryKey: queryKeys.garminAuth(), queryFn: ({ signal }) => fetchGarminAuthStatus(signal), refetchInterval: GARMIN_AUTH_REFETCH_MS });

export const settingsQuery = () => queryOptions({ queryKey: queryKeys.settings(), queryFn: ({ signal }) => fetchSettings(signal) });

export const hrZonesQuery = () => queryOptions({ queryKey: queryKeys.hrZones(), queryFn: ({ signal }) => fetchHrZoneProfiles(signal) });

export const throttleQuery = () => queryOptions({ queryKey: queryKeys.throttle(), queryFn: ({ signal }) => fetchThrottle(signal) });

export const throttleHistoryQuery = (from: string, to: string) => queryOptions({ queryKey: queryKeys.throttleHistory(from, to), queryFn: ({ signal }) => fetchThrottleHistory(from, to, signal) });

export const dayTagsQuery = (from: string, to: string) => queryOptions({ queryKey: queryKeys.dayTags(from, to), queryFn: ({ signal }) => fetchDayTags(from, to, signal) });

export const summaryQuery = (from: string, to: string) => queryOptions({ queryKey: queryKeys.summary(from, to), queryFn: ({ signal }) => fetchSummary(from, to, signal) });

export const weeklyQuery = (from: string, to: string) => queryOptions({ queryKey: queryKeys.weekly(from, to), queryFn: ({ signal }) => fetchWeekly(from, to, signal) });

export const runComparisonsQuery = (from: string, to: string) => queryOptions({ queryKey: queryKeys.runComparisons(from, to), queryFn: ({ signal }) => fetchRunComparisons(from, to, signal) });

export const strengthQuery = (from: string, to: string) => queryOptions({ queryKey: queryKeys.strength(from, to), queryFn: ({ signal }) => fetchStrength(from, to, signal) });

export const activityDetailQuery = (activityId: number | null) => queryOptions({ queryKey: queryKeys.activity(activityId!), queryFn: ({ signal }) => fetchActivityDetail(activityId!, signal), enabled: activityId !== null });

export const wellnessQuery = (from: string, to: string, family: string, metrics: readonly string[]) => queryOptions({ queryKey: queryKeys.wellness(from, to, family), queryFn: ({ signal }) => fetchWellness(from, to, metrics, signal) });

export const bodyQuery = (from: string, to: string) => queryOptions({ queryKey: queryKeys.body(from, to), queryFn: ({ signal }) => fetchBody(from, to, signal) });

export const bodyLastQuery = (kind: FitIndexKind) => queryOptions({ queryKey: queryKeys.bodyLast(kind), queryFn: ({ signal }) => fetchBodyLast(kind, signal) });

export const bodyGoalQuery = (date: string) => queryOptions({ queryKey: queryKeys.bodyGoal(date), queryFn: ({ signal }) => fetchBodyGoal(date, signal) });

export const hypothesesQuery = () => queryOptions({ queryKey: queryKeys.hypotheses(), queryFn: ({ signal }) => fetchHypotheses(signal) });

/** One client per app (and per test): no refetch on focus; `retry` is off in tests. `gcTime` is `Infinity` so persisted entries never hit the 32-bit `setTimeout` cap; 30-day expiry is enforced on restore via `maxAge`. */
export function createQueryClient(retry: boolean | number = 1): QueryClient {
	return new QueryClient({ defaultOptions: { queries: { retry, refetchOnWindowFocus: false, staleTime: 30_000, gcTime: Infinity } } });
}
