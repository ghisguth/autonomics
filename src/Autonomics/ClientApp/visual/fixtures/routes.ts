import { garminAuth, status, syncRuns } from "./shell";
import { settings } from "./settings";
import { defaultRange, throttleHistory, throttleToday } from "./throttle";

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
	body: unknown;
}

const routes: readonly FixtureRoute[] = [
	{ method: "GET", path: "status", query: {}, body: status },
	{ method: "GET", path: "auth/garmin/status", query: {}, body: garminAuth },
	{ method: "GET", path: "sync/runs", query: { limit: 1 }, body: syncRuns },
	{ method: "GET", path: "settings", query: {}, body: settings },
	{ method: "GET", path: "throttle", query: {}, body: throttleToday },
	{ method: "GET", path: "throttle/history", query: { from: defaultRange.from, to: defaultRange.to }, body: throttleHistory },
];

function sameQuery(search: URLSearchParams, expected: Query): boolean {
	const entries = Object.entries(expected).filter(([, value]) => value !== undefined);
	return [...search.keys()].length === entries.length && entries.every(([key, value]) => search.get(key) === String(value));
}

/** The fixture for `method url`; throws {@link UnmappedRequestError} (with the URL in its message) when there is none. */
export function answerApi(method: string, url: URL): ApiAnswer {
	const path = url.pathname.startsWith(API_PREFIX) ? url.pathname.slice(API_PREFIX.length) : null;
	const route = path === null ? undefined : routes.find((candidate) => candidate.method === method && candidate.path === path && sameQuery(url.searchParams, candidate.query));
	if (route === undefined) {
		throw new UnmappedRequestError(method, url.toString());
	}

	return { status: 200, body: route.body };
}
