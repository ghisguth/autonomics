import type { QueryClient } from "@tanstack/react-query";

/** Returns the oldest `dataUpdatedAt` epoch ms among currently observed successful queries, or `null` if none has data. */
export function oldestObservedDataTime(queryClient: QueryClient): number | null {
	let oldest: number | null = null;
	for (const query of queryClient.getQueryCache().getAll()) {
		if (query.getObserversCount() === 0 || query.state.status !== "success" || query.state.dataUpdatedAt <= 0) {
			continue;
		}

		if (oldest === null || query.state.dataUpdatedAt < oldest) {
			oldest = query.state.dataUpdatedAt;
		}
	}

	return oldest;
}
