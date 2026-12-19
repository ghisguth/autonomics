import { onlineManager, type FetchQueryOptions, type QueryClient, type QueryKey } from "@tanstack/react-query";
import { bodyGoalQuery, bodyQuery, dayTagsQuery, hrZonesQuery, hypothesesQuery, runComparisonsQuery, settingsQuery, strengthQuery, summaryQuery, throttleHistoryQuery, throttleQuery, weeklyQuery, wellnessQuery } from "../api/queries";
import { SNAPSHOT_FAMILY, SNAPSHOT_METRICS } from "../dashboard/snapshot";
import { addDays, DEFAULT_PRESET, MAX_RANGE_DAYS, presetRange } from "../dateRange/range";
import { metricsOf, wellnessFamilies } from "../wellness/wellnessFamilies";

/** The 15 default-range queries prefetched once online so every page opens offline with cached data. */
export function defaultPrefetchQueries(today: string) {
	const { from, to } = presetRange(DEFAULT_PRESET, today);
	const lookbackFrom = addDays(today, 1 - MAX_RANGE_DAYS);
	const defaultWellness = wellnessFamilies[0];

	return [
		// Dashboard
		throttleQuery(),
		throttleHistoryQuery(from, to),
		dayTagsQuery(from, to),
		wellnessQuery(from, to, SNAPSHOT_FAMILY, SNAPSHOT_METRICS),
		summaryQuery(lookbackFrom, today),
		// Summary
		summaryQuery(from, to),
		weeklyQuery(from, to),
		// Runs
		runComparisonsQuery(from, to),
		// Strength
		strengthQuery(from, to),
		// Wellness (default "vo2")
		wellnessQuery(from, to, defaultWellness.id, metricsOf(defaultWellness)),
		// Body (default "scale")
		bodyQuery(from, to),
		bodyGoalQuery(to),
		// Hypotheses
		hypothesesQuery(),
		// Settings read
		settingsQuery(),
		hrZonesQuery(),
	] as const;
}

/** Runs one prefetch pass across every page's default range when online; skipped when offline. */
export async function prefetchDefaults(queryClient: QueryClient, today: string, isOnline: boolean = onlineManager.isOnline()): Promise<void> {
	if (!isOnline) {
		return;
	}

	await Promise.allSettled(defaultPrefetchQueries(today).map((options) => queryClient.prefetchQuery(options as FetchQueryOptions<unknown, Error, unknown, QueryKey>)));
}
