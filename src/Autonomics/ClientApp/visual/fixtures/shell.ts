import type { GarminAuthStatusResponse, StatusResponse, SyncRunDto } from "../../src/api/types";
import { FROZEN_NOW, minutesBeforeNow } from "./clock";

/** `GET /api/status`: invented service info. */
export const status: StatusResponse = {
	application: "Autonomics",
	version: "0.0.0-visual",
	environment: "Visual",
	serverTimeUtc: new Date(FROZEN_NOW).toISOString(),
	database: "reachable",
	blobDatabase: "reachable",
};

/** `GET /api/auth/garmin/status`: a connected session. */
export const garminAuth: GarminAuthStatusResponse = { status: "connected", updatedAt: minutesBeforeNow(60 * 20), lastError: null };

/** `GET /api/sync/runs?limit=1`: one finished scheduled run a few minutes old. */
export const syncRuns: SyncRunDto[] = [{ id: 41, trigger: "schedule", status: "succeeded", startedAt: minutesBeforeNow(18), finishedAt: minutesBeforeNow(17), dailyUpserts: 2, activitiesAdded: 1, error: null }];

/** `GET /api/auth/garmin/status` in the `garmin-expired` scenario: the stored session ran out. */
export const garminAuthExpired: GarminAuthStatusResponse = { status: "expired", updatedAt: minutesBeforeNow(60 * 80), lastError: null };
