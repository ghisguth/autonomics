import type { SyncRunDto } from "../api/types";

/** Minutes Garmin calls stay paused after a rate limit, a block or an outage (`SyncRunStore.CoolDown`, 30 min). */
const COOL_DOWN_TEXT = "Garmin calls stop for 30 minutes.";

const DAY = /^(.*?)\s*(\d{4}-\d{2}-\d{2})$/;

/** `stats_and_body 2026-12-11` as `stats_and_body for 2026-12-11`; a step without a day stays as it is. */
function target(step: string): string {
	const match = DAY.exec(step);
	return match && match[1] !== "" ? `${match[1]} for ${match[2]}` : step;
}

const bare: Record<string, string> = {
	Abandoned: "The run was interrupted before it could record its end.",
	Cancelled: "The app stopped while the sync was running.",
	CoolingDown: "Skipped: Garmin calls are paused after a rate limit, a block or an outage.",
	Unavailable: "Garmin access was not available, so nothing was fetched.",
	ProjectionFailed: "The data was stored, but building the daily tables from it failed; Reprocess repairs it.",
};

const atStep: Record<string, (t: string) => string> = {
	RateLimited: (t) => `Garmin answered ${t} with a rate limit; ${COOL_DOWN_TEXT}`,
	Blocked: (t) => `Garmin answered ${t} with an HTML error page; ${COOL_DOWN_TEXT}`,
	Outage: (t) => `Garmin answered ${t} with an HTML error page (Garmin is down); ${COOL_DOWN_TEXT}`,
	Unauthorized: (t) => `Garmin refused the login at ${t}, even after a token refresh; connect Garmin again.`,
	Rejected: (t) => `Garmin rejected the request for ${t}.`,
	ServerError: (t) => `Garmin had a server error at ${t}.`,
	Transport: (t) => `The connection to Garmin failed or timed out at ${t}.`,
	Unexpected: (t) => `Garmin answered ${t} with something unexpected.`,
	PrivacyProtected: (t) => `Garmin hides the summary at ${t} (privacy setting), so nothing was stored.`,
	StoreFailed: (t) => `Storing the answer for ${t} failed.`,
	BadStartTime: (t) => `Garmin gave ${t} a start time that could not be read.`,
	Unparseable: (t) => `Garmin's answer for ${t} could not be read.`,
};

function describeText(error: string): string {
	const known = bare[error];
	if (known !== undefined) {
		return known;
	}

	const partial = /^(\d+) failures?; first: (.+)$/.exec(error);
	if (partial) {
		const count = Number(partial[1]);
		return `${count} ${count === 1 ? "call" : "calls"} failed. The first: ${describeText(partial[2])}`;
	}

	const stop = /^(\w+) at (.+)$/.exec(error);
	const describe = stop ? atStep[stop[1]] : undefined;
	return stop && describe ? describe(target(stop[2])) : error;
}

/** The run's error in plain words, or `null` for a run with nothing to explain; an unknown error is shown as it is. */
export function describeSyncError(run: Pick<SyncRunDto, "status" | "error">): string | null {
	if (run.error === null || run.error === "") {
		return run.status === "skipped" ? "Skipped: Garmin is not connected." : null;
	}

	return describeText(run.error);
}
