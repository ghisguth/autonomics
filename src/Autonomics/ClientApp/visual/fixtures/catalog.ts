import { settings } from "./settings";
import { garminAuth, status, syncRuns } from "./shell";
import { throttleHistory, throttleToday } from "./throttle";

/** A fixture and the wire DTO (a key of `wireContract.json` `types`) it must match. */
export interface CatalogEntry {
	dto: string;
	value: unknown;
}

/** Every fixture value the visual run serves, by DTO; `fixtures.test.ts` checks each against `wireContract.json`. */
export const catalog: readonly CatalogEntry[] = [
	{ dto: "StatusResponse", value: status },
	{ dto: "GarminAuthStatusResponse", value: garminAuth },
	...syncRuns.map((value) => ({ dto: "SyncRunDto", value })),
	{ dto: "SettingsDto", value: settings },
	{ dto: "ThrottleDayDto", value: throttleToday },
	...throttleHistory.map((value) => ({ dto: "ThrottleDayDto", value })),
];
