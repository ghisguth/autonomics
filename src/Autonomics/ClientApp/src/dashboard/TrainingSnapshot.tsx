import { useQuery, type UseQueryResult } from "@tanstack/react-query";
import { useLocation } from "react-router";
import { describeError } from "../api/client";
import { runComparisonsQuery, strengthQuery, wellnessQuery } from "../api/queries";
import { useDateRange } from "../dateRange/useDateRange";
import { useToday } from "../dateRange/useToday";
import { SNAPSHOT_FAMILY, SNAPSHOT_METRICS, snapshotWindows } from "./snapshot";
import { TrainingSnapshotView, type Remote } from "./TrainingSnapshotView";

function remote<T>(query: UseQueryResult<T>): Remote<T> {
	if (query.isPending) {
		return { state: "pending" };
	}

	return query.isError ? { state: "error", message: describeError(query.error) } : { state: "ready", data: query.data };
}

/** The training snapshot of the range in the URL: three reads, every window ending on the range end; the runs and strength reads share their pages' cache entries. */
export function TrainingSnapshot() {
	const today = useToday();
	const range = useDateRange();
	const { search } = useLocation();
	const windows = snapshotWindows(range);
	const wellness = useQuery(wellnessQuery(windows.wellness.from, windows.wellness.to, SNAPSHOT_FAMILY, SNAPSHOT_METRICS));
	const runs = useQuery(runComparisonsQuery(windows.activity.from, windows.activity.to));
	const strength = useQuery(strengthQuery(windows.activity.from, windows.activity.to));

	return <TrainingSnapshotView range={range} today={today} search={search} wellness={remote(wellness)} runs={remote(runs)} strength={remote(strength)} />;
}
