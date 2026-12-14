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

	// WCAG 2.1 through the path a browser resolves: oklch -> oklab -> LMS' -> linear sRGB. The matrix
	// already returns linear light, so no sRGB transfer function goes here (applying it twice produced
	// the old, wrong ratios); out-of-gamut components clip to [0,1] the way Chromium does.
	function oklchOf(value: string): [number, number, number] {
		const parts = (value.match(/oklch\(([^)]+)\)/)?.[1] ?? "").split(/[\s,]+/).map((p) => Number(p.replace("%", "")));
		expect(parts, `${value} is oklch(L% C H)`).toHaveLength(3);
		expect(parts.every(Number.isFinite), `${value} has three numbers`).toBe(true);
		return [parts[0] / 100, parts[1], parts[2]];
	}

	function contrast(fg: string, bg: string): number {
		const luminance = (value: string) => {
			const [l, c, h] = oklchOf(value);
			const rad = (h * Math.PI) / 180;
			const a = c * Math.cos(rad);
			const b = c * Math.sin(rad);
			const lms = [(l + 0.3963377774 * a + 0.2158037573 * b) ** 3, (l - 0.1055613458 * a - 0.0638541728 * b) ** 3, (l - 0.0894841775 * a - 1.291485548 * b) ** 3];
			const [r, g, blue] = [
				4.0767416621 * lms[0] - 3.3077115913 * lms[1] + 0.2309699292 * lms[2],
				-1.2684380046 * lms[0] + 2.6097574011 * lms[1] - 0.3413193965 * lms[2],
				-0.0041960863 * lms[0] - 0.7034186147 * lms[1] + 1.707614701 * lms[2],
			].map((v) => Math.min(1, Math.max(0, v)));
			return 0.2126 * r + 0.7152 * g + 0.0722 * blue;
		};
		const [hi, lo] = [luminance(fg), luminance(bg)].sort((x, y) => y - x);
		return (hi + 0.05) / (lo + 0.05);
	}

	function token(theme: string, name: string): string {
		const value = block(theme).match(new RegExp(`${name}:\\s*([^;]+);`))?.[1] ?? "";
		expect(value, `${theme} defines ${name}`).not.toBe("");
		return value;
	}

	it("keeps text and brand tokens at 4.5:1 contrast", () => {
		// Pin the helper on reference pairs before trusting it: a double-linearising helper fails these.
		expect(contrast("oklch(62.3% 0.214 259)", "oklch(100% 0 0)")).toBeCloseTo(3.75, 1);
		expect(contrast("oklch(55.1% 0.027 264)", "oklch(100% 0 0)")).toBeCloseTo(4.84, 1);

		const pairs: Array<[string, string, string]> = [
			[":root", "--brand", "--background"],
			[":root", "--brand", "--surface"],
			[":root", "--brand", "--surface-muted"],
			[":root", "--text-faint", "--background"],
			[":root", "--text-faint", "--surface"],
			[":root", "--text-faint", "--surface-muted"],
			[".dark", "--brand", "--background"],
			[".dark", "--brand", "--surface"],
			[".dark", "--brand", "--surface-muted"],
			[".dark", "--text-faint", "--background"],
			[".dark", "--text-faint", "--surface"],
			[".dark", "--text-faint", "--surface-muted"],
		];
		for (const [theme, fg, bg] of pairs) {
			expect(contrast(token(theme, fg), token(theme, bg)), `${theme} ${fg} on ${bg} reaches 4.5:1`).toBeGreaterThanOrEqual(4.5);
		}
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
