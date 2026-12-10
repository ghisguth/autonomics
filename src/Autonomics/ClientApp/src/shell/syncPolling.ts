import type { SyncRunDto } from "../api/types";

/** How often the newest run is re-read (ms): every 5 s while it runs, so the page follows a manual sync, else every minute. */
export function syncRunsRefetchInterval(latest: SyncRunDto | undefined): number {
	return latest?.status === "running" ? 5000 : 60_000;
}

/**
 * Whether the data behind the page has changed since the previous reading of the newest run: the run is finished and it
 * is either the one that was running, or a newer one (a short sync can finish between two reads without ever being seen
 * running). Any terminal status counts: a failed run may have stored and re-projected rows. `previous` is `undefined` until
 * a read succeeded and `null` after one that found no run, so the first run of an empty list counts; a first reading that
 * already holds a run never does.
 */
export function shouldInvalidateSyncResources(previous: SyncRunDto | null | undefined, latest: SyncRunDto | undefined): boolean {
	if (previous === undefined || !latest || latest.status === "running") {
		return false;
	}

	if (previous === null) {
		return true;
	}

	return latest.id > previous.id || (latest.id === previous.id && previous.status === "running");
}
