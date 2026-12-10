import { QueryClient, queryOptions } from "@tanstack/react-query";
import { fetchBody, fetchHrZoneProfiles, fetchRunComparisons, fetchSettings, fetchStatus, fetchStrength, fetchSummary, fetchSyncRuns, fetchThrottle, fetchThrottleHistory, fetchWeekly, fetchWellness } from "./client";

/** Query keys are `[resource, ...params]`, so a resource is invalidated by its first element. */
export const queryKeys = {
	status: () => ["status"] as const,
	syncRuns: (limit: number) => ["sync-runs", limit] as const,
	settings: () => ["settings"] as const,
	hrZones: () => ["settings", "hr-zones"] as const,
	throttle: () => ["throttle"] as const,
	throttleHistory: (from: string, to: string) => ["throttle", "history", from, to] as const,
	summary: (from: string, to: string) => ["summary", from, to] as const,
	weekly: (from: string, to: string) => ["weekly", from, to] as const,
	runComparisons: (from: string, to: string) => ["runs", "comparisons", from, to] as const,
	strength: (from: string, to: string) => ["strength", from, to] as const,
	wellness: (from: string, to: string, family: string) => ["wellness", from, to, family] as const,
	body: (from: string, to: string) => ["body", from, to] as const,
};

/** Resources that a FitIndex upload changes. */
export const bodyResources = ["body", "weekly", "summary"] as const;

export const statusQuery = () => queryOptions({ queryKey: queryKeys.status(), queryFn: ({ signal }) => fetchStatus(signal) });

export const syncRunsQuery = (limit: number) => queryOptions({ queryKey: queryKeys.syncRuns(limit), queryFn: ({ signal }) => fetchSyncRuns(limit, signal) });

export const settingsQuery = () => queryOptions({ queryKey: queryKeys.settings(), queryFn: ({ signal }) => fetchSettings(signal) });

export const hrZonesQuery = () => queryOptions({ queryKey: queryKeys.hrZones(), queryFn: ({ signal }) => fetchHrZoneProfiles(signal) });

export const throttleQuery = () => queryOptions({ queryKey: queryKeys.throttle(), queryFn: ({ signal }) => fetchThrottle(signal) });

export const throttleHistoryQuery = (from: string, to: string) => queryOptions({ queryKey: queryKeys.throttleHistory(from, to), queryFn: ({ signal }) => fetchThrottleHistory(from, to, signal) });

export const summaryQuery = (from: string, to: string) => queryOptions({ queryKey: queryKeys.summary(from, to), queryFn: ({ signal }) => fetchSummary(from, to, signal) });

export const weeklyQuery = (from: string, to: string) => queryOptions({ queryKey: queryKeys.weekly(from, to), queryFn: ({ signal }) => fetchWeekly(from, to, signal) });

export const runComparisonsQuery = (from: string, to: string) => queryOptions({ queryKey: queryKeys.runComparisons(from, to), queryFn: ({ signal }) => fetchRunComparisons(from, to, signal) });

export const strengthQuery = (from: string, to: string) => queryOptions({ queryKey: queryKeys.strength(from, to), queryFn: ({ signal }) => fetchStrength(from, to, signal) });

export const wellnessQuery = (from: string, to: string, family: string, metrics: readonly string[]) => queryOptions({ queryKey: queryKeys.wellness(from, to, family), queryFn: ({ signal }) => fetchWellness(from, to, metrics, signal) });

export const bodyQuery = (from: string, to: string) => queryOptions({ queryKey: queryKeys.body(from, to), queryFn: ({ signal }) => fetchBody(from, to, signal) });

/** One client per app (and per test): no refetch on focus; `retry` is off in tests. */
export function createQueryClient(retry: boolean | number = 1): QueryClient {
	return new QueryClient({ defaultOptions: { queries: { retry, refetchOnWindowFocus: false, staleTime: 30_000 } } });
}
