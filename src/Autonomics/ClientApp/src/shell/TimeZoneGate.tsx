import { useQuery } from "@tanstack/react-query";
import type { ReactNode } from "react";
import { statusQuery } from "../api/queries";
import { TimeZoneContext } from "../dateRange/timeZone";

function isKnownZone(timeZone: string): boolean {
	try {
		new Intl.DateTimeFormat("en-US", { timeZone });
		return true;
	} catch {
		return false;
	}
}

/** Renders nothing of the app until `GET /api/status` has said which calendar zone applies, then provides it to the tree. */
export function TimeZoneGate({ children }: { children: ReactNode }) {
	const { data: status, error } = useQuery(statusQuery());

	// A later refetch failure keeps the known zone (and the app) on screen; only a missing zone shows the error.
	if (!status) {
		return error ? <p className="text-bad p-4">API unreachable: {error.message}</p> : <p className="text-muted p-4">Loading…</p>;
	}

	if (!isKnownZone(status.timeZone)) {
		return <p className="text-bad p-4">Unknown time zone: {status.timeZone}</p>;
	}

	return <TimeZoneContext.Provider value={status.timeZone}>{children}</TimeZoneContext.Provider>;
}
