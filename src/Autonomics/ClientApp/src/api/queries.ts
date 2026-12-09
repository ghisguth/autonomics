import { QueryClient, queryOptions } from "@tanstack/react-query";
import { fetchStatus, fetchSyncRuns } from "./client";

/** Query keys are `[resource, ...params]`, so a resource is invalidated by its first element. */
export const queryKeys = {
	status: () => ["status"] as const,
	syncRuns: (limit: number) => ["sync-runs", limit] as const,
};

/** Resources that a FitIndex upload changes. */
export const bodyResources = ["body", "weekly", "summary"] as const;

export const statusQuery = () => queryOptions({ queryKey: queryKeys.status(), queryFn: ({ signal }) => fetchStatus(signal) });

export const syncRunsQuery = (limit: number) => queryOptions({ queryKey: queryKeys.syncRuns(limit), queryFn: ({ signal }) => fetchSyncRuns(limit, signal) });

/** One client per app (and per test): no refetch on focus; `retry` is off in tests. */
export function createQueryClient(retry: boolean | number = 1): QueryClient {
	return new QueryClient({ defaultOptions: { queries: { retry, refetchOnWindowFocus: false, staleTime: 30_000 } } });
}
