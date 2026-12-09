import { QueryClient, queryOptions } from "@tanstack/react-query";
import { fetchSettings, fetchStatus, fetchSyncRuns, fetchThrottle, fetchThrottleHistory } from "./client";

/** Query keys are `[resource, ...params]`, so a resource is invalidated by its first element. */
export const queryKeys = {
	status: () => ["status"] as const,
	syncRuns: (limit: number) => ["sync-runs", limit] as const,
	settings: () => ["settings"] as const,
	throttle: () => ["throttle"] as const,
	throttleHistory: (from: string, to: string) => ["throttle", "history", from, to] as const,
};

/** Resources that a FitIndex upload changes. */
export const bodyResources = ["body", "weekly", "summary"] as const;

export const statusQuery = () => queryOptions({ queryKey: queryKeys.status(), queryFn: ({ signal }) => fetchStatus(signal) });

export const syncRunsQuery = (limit: number) => queryOptions({ queryKey: queryKeys.syncRuns(limit), queryFn: ({ signal }) => fetchSyncRuns(limit, signal) });

export const settingsQuery = () => queryOptions({ queryKey: queryKeys.settings(), queryFn: ({ signal }) => fetchSettings(signal) });

export const throttleQuery = () => queryOptions({ queryKey: queryKeys.throttle(), queryFn: ({ signal }) => fetchThrottle(signal) });

export const throttleHistoryQuery = (from: string, to: string) => queryOptions({ queryKey: queryKeys.throttleHistory(from, to), queryFn: ({ signal }) => fetchThrottleHistory(from, to, signal) });

/** One client per app (and per test): no refetch on focus; `retry` is off in tests. */
export function createQueryClient(retry: boolean | number = 1): QueryClient {
	return new QueryClient({ defaultOptions: { queries: { retry, refetchOnWindowFocus: false, staleTime: 30_000 } } });
}
