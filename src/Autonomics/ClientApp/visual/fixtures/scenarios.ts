/** The variants of the fixture set a test selects with `test.use({ scenario })`; `normal` is the default. */
export const SCENARIOS = ["normal", "red-day", "empty", "garmin-expired", "sync-failed", "api-error"] as const;

export type Scenario = (typeof SCENARIOS)[number];

/** The endpoints the `api-error` scenario answers with a 500 problem detail: one per page that is shot in it. */
export const FAILING_PATHS: ReadonlySet<string> = new Set(["throttle", "runs/comparisons"]);

/** The problem detail of the failing endpoints (`application/problem+json` shape). */
export const serverProblem = { type: "about:blank", title: "Internal Server Error", status: 500, detail: "The visual fixture failed on purpose." };
