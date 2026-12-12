import { describe, expect, it } from "vitest";
import type { SyncRunStatus } from "../api/types";
import { describeSyncError } from "./syncError";

const cases: [string, SyncRunStatus, string | null, string | null][] = [
	["abandoned", "failed", "Abandoned", "The run was interrupted before it could record its end."],
	["cancelled", "failed", "Cancelled", "The app stopped while the sync was running."],
	["cooling down", "skipped", "CoolingDown", "Skipped: Garmin calls are paused after a rate limit, a block or an outage."],
	["not connected", "skipped", null, "Skipped: Garmin is not connected."],
	["rate limited", "failed", "RateLimited at sleep 2026-12-11", "Garmin answered sleep for 2026-12-11 with a rate limit; Garmin calls stop for 30 minutes."],
	["blocked", "failed", "Blocked at stats_and_body 2026-12-11", "Garmin answered stats_and_body for 2026-12-11 with an HTML error page; Garmin calls stop for 30 minutes."],
	["outage", "failed", "Outage at stats_and_body 2026-12-11", "Garmin answered stats_and_body for 2026-12-11 with an HTML error page (Garmin is down); Garmin calls stop for 30 minutes."],
	["unauthorized", "failed", "Unauthorized at open", "Garmin refused the login at open, even after a token refresh; connect Garmin again."],
	["rejected", "failed", "Rejected at hrv 2026-12-10", "Garmin rejected the request for hrv for 2026-12-10."],
	["server error", "failed", "ServerError at steps 2026-12-09", "Garmin had a server error at steps for 2026-12-09."],
	["transport", "failed", "Transport at respiration 2026-12-08", "The connection to Garmin failed or timed out at respiration for 2026-12-08."],
	["unexpected", "failed", "Unexpected at profile", "Garmin answered profile with something unexpected."],
	["privacy protected", "failed", "PrivacyProtected at stats_and_body 2026-12-08", "Garmin hides the summary at stats_and_body for 2026-12-08 (privacy setting), so nothing was stored."],
	["store failed", "failed", "StoreFailed at download 4711", "Storing the answer for download 4711 failed."],
	["bad start time", "failed", "BadStartTime at activity 4711", "Garmin gave activity 4711 a start time that could not be read."],
	["unparseable", "failed", "Unparseable at activities 2026-12-07", "Garmin's answer for activities for 2026-12-07 could not be read."],
	["unavailable", "failed", "Unavailable", "Garmin access was not available, so nothing was fetched."],
	["projection failed", "failed", "ProjectionFailed", "The data was stored, but building the daily tables from it failed; Reprocess repairs it."],
	["partial run", "partial", "2 failures; first: Transport at sleep 2026-12-08", "2 calls failed. The first: The connection to Garmin failed or timed out at sleep for 2026-12-08."],
	["partial run, one failure", "partial", "1 failure; first: Blocked at sleep 2026-12-08", "1 call failed. The first: Garmin answered sleep for 2026-12-08 with an HTML error page; Garmin calls stop for 30 minutes."],
	["unknown kind", "failed", "Teapot at kettle 2026-12-01", "Teapot at kettle 2026-12-01"],
	["unknown bare text", "failed", "SomethingNew", "SomethingNew"],
	["no error", "succeeded", null, null],
];

describe("describeSyncError", () => {
	it.each(cases)("%s", (_name, status, error, expected) => {
		expect(describeSyncError({ status, error })).toBe(expected);
	});
});
