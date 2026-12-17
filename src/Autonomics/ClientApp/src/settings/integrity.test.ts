import { describe, expect, it } from "vitest";
import { createQueryClient, queryKeys } from "../api/queries";
import { refreshStoredWrite } from "./integrity";

/** The literal exclusions: the key family's own construction, and test files that quote the literal as seeds or assertions. */
const EXCLUDED = ["api/queries.ts"];

/** Every module's source under the app's `src/`, read raw; the scan root stays literal. */
const sources = import.meta.glob(["../**/*.ts", "../**/*.tsx"], { query: "?raw", eager: true, import: "default" }) as Record<string, string>;

describe("body-goal key family guard", () => {
	it('carries no hard-coded ["body", "goal"] prefix outside api/queries.ts', () => {
		const offenders = Object.entries(sources)
			.filter(([path]) => !EXCLUDED.some((name) => path.endsWith(name)) && !path.endsWith(".test.ts") && !path.endsWith(".test.tsx"))
			.filter(([, content]) => content.includes('["body", "goal"]'))
			.map(([path]) => path);
		expect(offenders).toEqual([]);
	});
});

// passes-at-base: keeps the recovery refresh covering every dated goal
it("invalidates both dated body-goal queries after a stored write", async () => {
	const queryClient = createQueryClient(false);
	queryClient.setQueryData(queryKeys.bodyGoal("2026-01-01"), {});
	queryClient.setQueryData(queryKeys.bodyGoal("2026-01-02"), {});
	await refreshStoredWrite(queryClient);
	expect(queryClient.getQueryState(queryKeys.bodyGoal("2026-01-01"))?.isInvalidated).toBe(true);
	expect(queryClient.getQueryState(queryKeys.bodyGoal("2026-01-02"))?.isInvalidated).toBe(true);
});
