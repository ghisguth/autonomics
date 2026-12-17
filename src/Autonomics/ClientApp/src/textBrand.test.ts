import { describe, expect, it } from "vitest";

/** The literal exclusions M6.47 names: the status bar's brand pulse, and test files that quote class names as strings. */
const EXCLUDED = ["StatusBar.tsx"];

/** Every component and module's source under the test's own directory (`src/`), read raw; the scan root stays literal. */
const sources = import.meta.glob(["./**/*.ts", "./**/*.tsx"], { query: "?raw", eager: true, import: "default" }) as Record<string, string>;

describe("text-brand guard", () => {
	// passes-at-base: keeps the M6.47 rule; the widened .ts scan has no offender today
	it("carries no text-brand class in any component or module outside StatusBar.tsx", () => {
		const offenders = Object.entries(sources)
			.filter(([path]) => !EXCLUDED.some((name) => path.endsWith(name)) && !path.endsWith(".test.ts") && !path.endsWith(".test.tsx"))
			.filter(([, content]) => content.includes("text-brand"))
			.map(([path]) => path);
		expect(offenders).toEqual([]);
	});
});
