import { ACTIVITY_RUN_ID, ACTIVITY_STRENGTH_ID, activityRunDetail, activityStrengthDetail } from "./activity";
import { runComparisons, runComparisonsEmpty } from "./runs";
import { bodyGoal, bodyLastScale, bodyLastTape, bodyReadings } from "./body";
import { dayTags } from "./dayTags";
import { hypotheses } from "./hypotheses";
import { FROZEN_TODAY } from "./clock";
import { hrZoneProfiles } from "./hrzones";
import { FAILING_PATHS, serverProblem, type Scenario } from "./scenarios";
import { settings } from "./settings";
import { garminAuth, garminAuthExpired, status, syncRuns, syncRunsFailed } from "./shell";
import { strength, strengthEmpty } from "./strength";
import { summary, summaryEmpty, weekly, weeklyEmpty } from "./summary";
import { defaultRange, throttleHistory, throttleRedHistory, throttleRedToday, throttleToday, throttleUnknownToday } from "./throttle";
import { wellnessResponse } from "./wellness";
import { SNAPSHOT_METRICS } from "../../src/dashboard/snapshot";
import { addDays, MAX_RANGE_DAYS } from "../../src/dateRange/range";
import { metricsOf, wellnessFamilies } from "../../src/wellness/wellnessFamilies";

/** Where the SPA's API lives (`apiUrl` in `src/api/client.ts`). */
export const API_PREFIX = "/autonomics/api/";

/** What the fixture server answers: a status and a JSON body. */
export interface ApiAnswer {
	status: number;
	body: unknown;
}

/** A request nothing in the fixtures answers: the visual run fails with the URL, so no real API can ever be reached. */
export class UnmappedRequestError extends Error {
	constructor(method: string, url: string) {
		super(`No fixture answers ${method} ${url}`);
		this.name = "UnmappedRequestError";
	}
}

/** Query values as the SPA sends them (`ApiQuery` in `src/api/client.ts`, which cannot be imported here: it reads `import.meta.env`). */
type Query = Record<string, string | number | undefined>;

interface FixtureRoute {
	method: string;
	path: string;
	/** The exact query the SPA sends; any other query is unmapped. */
	query: Query;
	/** The wire type of the answer (a key of `wireContract.json` `types`, `[]` for an array): `catalog.ts` checks it. */
	dto: string;
	/** The body in a scenario. */
	body: (scenario: Scenario) => unknown;
}

const range: Query = { from: defaultRange.from, to: defaultRange.to };
/** The Dashboard's getting-started check: the API maximum of 3660 days ending on the frozen day. */
const lookback: Query = { from: addDays(FROZEN_TODAY, 1 - MAX_RANGE_DAYS), to: FROZEN_TODAY };
const get = (path: string, query: Query, dto: string, body: FixtureRoute["body"]): FixtureRoute => ({ method: "GET", path, query, dto, body });

/** Every GET the SPA sends, with its fixture per scenario. `empty` answers every range endpoint with its empty shape. */
export const routes: readonly FixtureRoute[] = [
	get("status", {}, "StatusResponse", () => status),
	get("auth/garmin/status", {}, "GarminAuthStatusResponse", (scenario) => (scenario === "garmin-expired" ? garminAuthExpired : garminAuth)),
	get("sync/runs", { limit: 1 }, "SyncRunDto[]", (scenario) => (scenario === "sync-failed" ? syncRunsFailed : syncRuns)),
	// The status bar reads five runs to find the one behind a cool-down skip; the same runs answer, as no scenario holds a skip.
	get("sync/runs", { limit: 5 }, "SyncRunDto[]", (scenario) => (scenario === "sync-failed" ? syncRunsFailed : syncRuns)),
	get("settings", {}, "SettingsDto", () => settings),
	get("settings/hr-zones", {}, "HrZoneProfileDto[]", () => hrZoneProfiles),
	get("throttle", {}, "ThrottleDayDto", (scenario) => (scenario === "empty" ? throttleUnknownToday : scenario === "red-day" ? throttleRedToday : throttleToday)),
	get("throttle/history", range, "ThrottleDayDto[]", (scenario) => (scenario === "empty" ? [] : scenario === "red-day" ? throttleRedHistory : throttleHistory)),
	get("day-tags", range, "DayTagsDto[]", (scenario) => (scenario === "empty" ? [] : dayTags)),
	get("summary", range, "SummaryResponse", (scenario) => (scenario === "empty" ? summaryEmpty : summary)),
	// The Dashboard's getting-started check; without it every dashboard shot fails "No fixture answers".
	get("summary", lookback, "SummaryResponse", (scenario) => (scenario === "empty" ? summaryEmpty : summary)),
	get("weekly", range, "WeeklyResponse", (scenario) => (scenario === "empty" ? weeklyEmpty : weekly)),
	get("runs/comparisons", range, "RunComparisonsResponse", (scenario) => (scenario === "empty" ? runComparisonsEmpty : runComparisons)),
	get("strength", range, "StrengthResponse", (scenario) => (scenario === "empty" ? strengthEmpty : strength)),
	// The activity detail behind the drawer: one route per fixture id, scenario-independent like settings/hr-zones.
	get(`activities/${ACTIVITY_RUN_ID}`, {}, "ActivityDetailDto", () => activityRunDetail),
	get(`activities/${ACTIVITY_STRENGTH_ID}`, {}, "ActivityDetailDto", () => activityStrengthDetail),
	// One route per family: the `metrics` query is the family's own list, so a new family without a route is unmapped, never silently empty.
	...wellnessFamilies.map((family) => get("wellness", { ...range, metrics: metricsOf(family).join(",") }, "WellnessResponse", (scenario) => wellnessResponse(metricsOf(family), scenario === "empty"))),
	// The Dashboard's training snapshot reads its own metric list over 90 days ending on the range end; that window is `defaultRange`, so `range` is its query too.
	get("wellness", { ...range, metrics: SNAPSHOT_METRICS.join(",") }, "WellnessResponse", (scenario) => wellnessResponse(SNAPSHOT_METRICS, scenario === "empty")),
	get("body", range, "BodyMeasurementDto[]", (scenario) => (scenario === "empty" ? [] : bodyReadings)),
	// The Body page asks for the last reading of the shown kind when its range is empty; the same answers serve every scenario, as the notice names it either way.
	get("body/last", { kind: "scale" }, "BodyLastDto", () => bodyLastScale),
	get("body/last", { kind: "tape" }, "BodyLastDto", () => bodyLastTape),
	// The Goal card reads the verdict as of the range end; the goal query is enabled on the scale tab even when the range is empty, so the route answers in every scenario.
	get("body/goal", { date: defaultRange.to }, "BodyGoalDto", () => bodyGoal),
	// The hypotheses report reads the whole history, never the range: scenario-independent like settings/hr-zones.
	get("hypotheses", {}, "HypothesesResponse", () => hypotheses),
];

function sameQuery(search: URLSearchParams, expected: Query): boolean {
	const entries = Object.entries(expected).filter(([, value]) => value !== undefined);
	return [...search.keys()].length === entries.length && entries.every(([key, value]) => search.get(key) === String(value));
}

/** The fixture for `method url`; throws {@link UnmappedRequestError} (with the URL in its message) when there is none. */
export function answerApi(method: string, url: URL, scenario: Scenario = "normal"): ApiAnswer {
	const path = url.pathname.startsWith(API_PREFIX) ? url.pathname.slice(API_PREFIX.length) : null;
	const route = path === null ? undefined : routes.find((candidate) => candidate.method === method && candidate.path === path && sameQuery(url.searchParams, candidate.query));
	if (route === undefined) {
		throw new UnmappedRequestError(method, url.toString());
	}

	return scenario === "api-error" && FAILING_PATHS.has(route.path) ? { status: 500, body: serverProblem } : { status: 200, body: route.body(scenario) };
}
