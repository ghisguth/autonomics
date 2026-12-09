import { describe, expect, it } from "vitest";

const sources = import.meta.glob(["../../**/*.{ts,tsx}", "!../../components/charts/**"], { query: "?raw", import: "default", eager: true }) as Record<string, string>;

describe("recharts import guard", () => {
	it("sees the sources (the check below cannot pass on nothing)", () => {
		expect(Object.keys(sources).length).toBeGreaterThan(20);
	});

	// passes-at-base: a guard that holds today and fails the day a page imports recharts directly
	it("is imported only inside components/charts", () => {
		const offenders = Object.entries(sources)
			.filter(([, text]) => /from\s+["']recharts["']|import\s+["']recharts["']|require\(["']recharts["']\)/.test(text))
			.map(([path]) => path);
		expect(offenders).toEqual([]);
	});
});
