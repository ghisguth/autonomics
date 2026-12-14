import fs from "node:fs";
import path from "node:path";
import { expect, test as base, type Page, type PageAssertionsToHaveScreenshotOptions } from "@playwright/test";
import { FROZEN_NOW } from "../fixtures/clock";
import { THEME_KEY } from "../../src/shell/theme";
import type { Scenario } from "../fixtures/scenarios";
import { serveFixtures } from "./serve";

/** Where the run keeps `dist`, results and the report (`VISUAL_OUT`, set by `visual/run.sh`). */
export const OUT_DIR = process.env.VISUAL_OUT ?? "/out";

/** The tallest a full-page shot may be; a longer page is clipped so the baselines stay small. */
export const MAX_SHOT_HEIGHT = 4000;

/** Requests nothing could answer in the running test; {@link expectShot} fails on it before a baseline can be written. */
const unmappedRequests = new WeakMap<Page, string[]>();

/** The theme of a project: the ones named `*-dark` render dark, set by the init script before the first paint. */
export function themeOf(projectName: string): "light" | "dark" {
	return projectName.endsWith("-dark") ? "dark" : "light";
}

export const test = base.extend<{ fixtureServer: void; scenario: Scenario }>({
	scenario: ["normal", { option: true }],
	fixtureServer: [
		async ({ context, page, scenario }, use, testInfo) => {
			const unmapped = await serveFixtures(context, path.join(OUT_DIR, "dist"), scenario);
			unmappedRequests.set(page, unmapped);
			await page.clock.setFixedTime(FROZEN_NOW);
			await page.addInitScript(([key, theme]) => localStorage.setItem(key, theme), [THEME_KEY, themeOf(testInfo.project.name)]);
			await use();
			expect(unmapped, "every request must be answered by a fixture").toEqual([]);
		},
		{ auto: true },
	],
});

/** Waits until the page is painted and still: fonts loaded, no loading text left, every chart laid out. */
export async function settle(page: Page): Promise<void> {
	await page.waitForLoadState("networkidle");
	await expect(page.getByText(/^Loading/)).toHaveCount(0);
	await page.evaluate(() => document.fonts.ready);
	await page.waitForFunction(() => [...document.querySelectorAll(".recharts-surface")].every((surface) => surface.getBoundingClientRect().width > 0));
}

/**
 * The pixelmatch YIQ distance a shot tolerates per channel: below the ~0.07 a same-hue token lightness shift reached
 * (M6.21, M6.40), so such a shift fails a shot instead of passing under pixelmatch's default 0.2. A shot that
 * legitimately needs looser passes its own `threshold` with a comment saying why.
 */
export const SHOT_THRESHOLD = 0.05;

/**
 * Full-page screenshot compared with `baselines/<spec>/<name>-<project>.png` (`snapshotPathTemplate`). A tolerance
 * looser than the default (`maxDiffPixels: 0`, {@link SHOT_THRESHOLD}) is passed per shot, with a comment saying why.
 * The expected path is appended to `produced.txt` so `make visual-accept` can delete baselines no test produces any
 * more.
 */
export async function expectShot(page: Page, name: string, options: PageAssertionsToHaveScreenshotOptions = {}): Promise<void> {
	await settle(page);
	// Before the shot: under --update-snapshots a screenshot of a broken page would otherwise be written as a baseline.
	expect(unmappedRequests.get(page), "every request must be answered by a fixture").toEqual([]);
	const info = test.info();
	fs.appendFileSync(path.join(OUT_DIR, "produced.txt"), `${info.snapshotPath(`${name}.png`)}\n`);
	const height = await page.evaluate(() => document.documentElement.scrollHeight);
	const width = page.viewportSize()?.width ?? 0;
	const clip = height > MAX_SHOT_HEIGHT ? { x: 0, y: 0, width, height: MAX_SHOT_HEIGHT } : undefined;
	await expect(page).toHaveScreenshot(`${name}.png`, {
		fullPage: true,
		...(clip ? { clip } : {}),
		animations: "disabled",
		caret: "hide",
		maxDiffPixels: 0,
		threshold: SHOT_THRESHOLD,
		...options,
	});
}

export { expect };
