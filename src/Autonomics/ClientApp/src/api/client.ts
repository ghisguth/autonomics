import type { StatusResponse } from "./types";

/** Builds an API URL under the app's base path (`/autonomics/`); never hard-code `/api`. */
export function apiUrl(path: string): string {
	return `${import.meta.env.BASE_URL}api/${path.replace(/^\/+/, "")}`;
}

/** Fetches `GET /api/status`. */
export async function fetchStatus(signal?: AbortSignal): Promise<StatusResponse> {
	const response = await fetch(apiUrl("status"), { signal });
	if (!response.ok) {
		throw new Error(`GET /api/status failed with ${response.status}`);
	}

	return (await response.json()) as StatusResponse;
}
