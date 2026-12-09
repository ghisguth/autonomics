import { describe, expect, it } from "vitest";
import css from "./index.css?raw";

function block(selector: string): string {
	const start = css.indexOf(`${selector} {`);
	expect(start, `${selector} block`).toBeGreaterThanOrEqual(0);
	return css.slice(start, css.indexOf("\n}", start));
}

function names(text: string): string[] {
	return [...text.matchAll(/^\s*(--[\w-]+):/gm)].map((m) => m[1]);
}

const light = names(block(":root"));
const dark = names(block(".dark"));
const mapped = [...block("@theme inline").matchAll(/^\s*--color-[\w-]+:\s*var\((--[\w-]+)\);/gm)].map((m) => m[1]);

describe("design tokens", () => {
	it("finds the tokens (the checks below cannot pass on nothing)", () => {
		expect(light.length).toBeGreaterThanOrEqual(15);
		expect(dark.length).toBeGreaterThanOrEqual(15);
		expect(mapped.length).toBeGreaterThanOrEqual(15);
	});

	it("defines every :root token in .dark, and back", () => {
		expect(light.filter((name) => !dark.includes(name))).toEqual([]);
		expect(dark.filter((name) => !light.includes(name))).toEqual([]);
	});

	it("maps every token as var(--x) in @theme inline, and back", () => {
		expect(light.filter((name) => !mapped.includes(name))).toEqual([]);
		expect(mapped.filter((name) => !light.includes(name))).toEqual([]);
	});
});
