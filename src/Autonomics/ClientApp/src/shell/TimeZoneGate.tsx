import { useQuery } from "@tanstack/react-query";
import type { ReactNode } from "react";
import { statusQuery } from "../api/queries";
import { ServerTodayContext, TimeZoneContext } from "../dateRange/timeZone";

function isKnownZone(timeZone: string): boolean {
	try {
		new Intl.DateTimeFormat("en-US", { timeZone });
		return true;
	} catch {
		return false;
	}
}

/** How often the gate re-asks `GET /api/status` while no zone is known (ms). */
const ZONE_RETRY_MS = 5000;

/** Renders nothing of the app until `GET /api/status` has said which calendar zone applies, then provides the zone and the current day to the tree. */
export function TimeZoneGate({ children }: { children: ReactNode }) {
	const { data: status, error, refetch } = useQuery({ ...statusQuery(), refetchInterval: (query) => (query.state.data ? false : ZONE_RETRY_MS) });

	// A later refetch failure keeps the known zone (and the app) on screen; only a missing zone shows the error.
	if (!status) {
		return error ? (
			<div className="flex items-center gap-3 p-4">
				<p className="text-bad">API unreachable: {error.message}</p>
				<button type="button" className="border-border rounded border px-2 py-1" onClick={() => void refetch()}>
					Retry
				</button>
			</div>
		) : (
			<p className="text-muted p-4">Loading…</p>
		);
	}

	if (!isKnownZone(status.timeZone)) {
		return <p className="text-bad p-4">Unknown time zone: {status.timeZone}</p>;
	}

	return (
		<TimeZoneContext.Provider value={status.timeZone}>
			<ServerTodayContext.Provider value={status.today}>{children}</ServerTodayContext.Provider>
		</TimeZoneContext.Provider>
	);
}
