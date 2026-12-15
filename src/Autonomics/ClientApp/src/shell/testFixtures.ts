import type { GarminAuthStatusResponse, SyncRunDto } from "../api/types";

/** A Garmin connection state; defaults to a connected session. */
export function authStatus(overrides: Partial<GarminAuthStatusResponse> = {}): GarminAuthStatusResponse {
	return { status: "connected", updatedAt: "2026-12-10T07:00:00Z", lastError: null, ...overrides };
}

/** A sync run; defaults to a finished scheduled one. */
export function syncRun(overrides: Partial<SyncRunDto> = {}): SyncRunDto {
	return {
		id: 7,
		trigger: "schedule",
		status: "succeeded",
		startedAt: "2026-12-09T11:59:00Z",
		finishedAt: "2026-12-09T12:00:00Z",
		dailyUpserts: 3,
		activitiesAdded: 1,
		error: null,
		windowFrom: null,
		windowTo: null,
		resumeFrom: null,
		failures: 0,
		failedEndpoints: [],
		failedSteps: [],
		coolDownUntil: null,
		...overrides,
	};
}

/** A fetch mock that answers by path (below `/autonomics/api/`) with JSON, or the given response; an unknown path fails the test loudly. */
export function answerByPath(routes: Record<string, () => Response>): (input: RequestInfo | URL) => Promise<Response> {
	return async (input) => {
		const path = String(input).replace("/autonomics/api/", "").split("?")[0];
		const route = routes[path];
		if (!route) {
			throw new Error(`Unexpected request to ${String(input)}`);
		}

		return route();
	};
}

export function json(body: unknown, status = 200): Response {
	return new Response(JSON.stringify(body), { status });
}

export function problem(status: number, type: string, title: string): Response {
	return new Response(JSON.stringify({ type, title, status }), { status, headers: { "Content-Type": "application/problem+json" } });
}
