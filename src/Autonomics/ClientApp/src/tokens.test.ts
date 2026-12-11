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

describe("chart tokens", () => {
	const chart = [1, 2, 3, 4, 5, 6].map((n) => `--chart-${n}`);

	it("defines six chart colours in both themes and maps them as colours", () => {
		expect(chart.filter((name) => !light.includes(name))).toEqual([]);
		expect(chart.filter((name) => !dark.includes(name))).toEqual([]);
		expect(chart.filter((name) => !mapped.includes(name))).toEqual([]);
	});
});

describe("band tokens", () => {
	const bands = ["positive", "negative", "neutral"].map((tone) => `--chart-band-${tone}`);
	const value = (theme: string, name: string) => block(theme).match(new RegExp(`${name}:\\s*([^;]+);`))?.[1] ?? "";

	it("defines the three band tokens in both themes and maps them as colours", () => {
		expect(bands.filter((name) => !light.includes(name))).toEqual([]);
		expect(bands.filter((name) => !dark.includes(name))).toEqual([]);
		expect(bands.filter((name) => !mapped.includes(name))).toEqual([]);
	});

	it("keeps them translucent, a mix with transparent rather than an opaque colour", () => {
		for (const theme of [":root", ".dark"]) {
			for (const name of bands) {
				const mix = value(theme, name).match(/^color-mix\(in oklch, var\(--[\w-]+\) (\d+)%, transparent\)$/);
				expect(mix, `${theme} ${name}`).not.toBeNull();
				expect(Number(mix?.[1])).toBeLessThanOrEqual(20);
			}
		}
	});
});
