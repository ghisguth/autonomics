import { routes } from "./routes";
import { SCENARIOS } from "./scenarios";
import { answerApi, API_PREFIX } from "./routes";

/** A fixture and the wire DTO (a key of `wireContract.json` `types`, `[]` for an array) it must match. */
export interface CatalogEntry {
	dto: string;
	/** `<path> <scenario>`, for the failure message. */
	label: string;
	value: unknown;
}

/** Every fixture value the visual run can serve (each route in each scenario that answers 200); `fixtures.test.ts` checks each against `wireContract.json`. */
export const catalog: readonly CatalogEntry[] = routes.flatMap((route) =>
	SCENARIOS.flatMap((scenario) => {
		const url = new URL(`http://autonomics.visual${API_PREFIX}${route.path}?${new URLSearchParams(Object.entries(route.query).map(([key, value]) => [key, String(value)]))}`);
		const answer = answerApi(route.method, url, scenario);
		return answer.status === 200 ? [{ dto: route.dto, label: `${route.path} ${scenario}`, value: answer.body }] : [];
	}),
);
