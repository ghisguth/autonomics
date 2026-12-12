import type { GarminAuthStatusResponse, StatusResponse, SyncRunDto } from "../../src/api/types";
import { FROZEN_NOW, minutesBeforeNow } from "./clock";

/** `GET /api/status`: invented service info, a version and environment as long as the real ones (a footer that cannot wrap shows). */
export const status: StatusResponse = {
	application: "Autonomics",
	version: "1.4.2-rc.12.build.7+8f3c2a1b9d4e7f60a5c1e2b3d4f5a6b7c8d9e0f1",
	commit: "8f3c2a1b9d4e7f60a5c1e2b3d4f5a6b7c8d9e0f1",
	environment: "Production",
	serverTimeUtc: new Date(FROZEN_NOW).toISOString(),
	database: "reachable",
	blobDatabase: "reachable",
	timeZone: "America/Los_Angeles",
};

/** `GET /api/auth/garmin/status`: a connected session. */
export const garminAuth: GarminAuthStatusResponse = { status: "connected", updatedAt: minutesBeforeNow(60 * 20), lastError: null };

/** `GET /api/sync/runs?limit=1`: one finished scheduled run a few minutes old. */
export const syncRuns: SyncRunDto[] = [
	{
		id: 41,
		trigger: "schedule",
		status: "succeeded",
		startedAt: minutesBeforeNow(18),
		finishedAt: minutesBeforeNow(17),
		dailyUpserts: 2,
		activitiesAdded: 1,
		error: null,
		windowFrom: null,
		windowTo: null,
		resumeFrom: null,
		failures: 0,
		failedEndpoints: [],
		coolDownUntil: null,
	},
];

/** `GET /api/sync/runs?limit=1` in the `sync-failed` scenario: a partial run with failed endpoints and a pause that is still running. */
export const syncRunsFailed: SyncRunDto[] = [
	{
		id: 42,
		trigger: "schedule",
		status: "partial",
		startedAt: minutesBeforeNow(12),
		finishedAt: minutesBeforeNow(11),
		dailyUpserts: 5,
		activitiesAdded: 0,
		error: "3 failures; first: Blocked at stats_and_body 2026-12-09",
		windowFrom: "2026-12-03",
		windowTo: "2026-12-09",
		resumeFrom: "2026-12-07",
		failures: 3,
		failedEndpoints: [
			{ section: "daily", name: "respiration", failed: 1 },
			{ section: "daily", name: "stats_and_body", failed: 1 },
			{ section: "activities", name: "activities", failed: 1 },
		],
		coolDownUntil: minutesBeforeNow(-19),
	},
];

/** `GET /api/auth/garmin/status` in the `garmin-expired` scenario: the stored session ran out. */
export const garminAuthExpired: GarminAuthStatusResponse = { status: "expired", updatedAt: minutesBeforeNow(60 * 80), lastError: null };
