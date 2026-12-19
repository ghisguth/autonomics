import path from "node:path";
import { defineConfig } from "@playwright/test";
import { ORIGIN } from "./support/serve";

const out = process.env.VISUAL_OUT ?? "/out";

/**
 * The visual run (`make visual`): Chromium in the pinned Playwright image, the SPA built on the host and served from
 * `$VISUAL_OUT/dist`, every API request answered from `fixtures/`. Baselines are the only repository path written, and
 * only by `make visual-accept`; results and the HTML report go to `$VISUAL_OUT`.
 */
export default defineConfig({
	testDir: ".",
	testMatch: "*.spec.ts",
	snapshotPathTemplate: "{testDir}/baselines/{testFileName}/{arg}-{projectName}{ext}",
	outputDir: path.join(out, "results"),
	reporter: [["list"], ["html", { open: "never", outputFolder: path.join(out, "report") }]],
	updateSnapshots: "none",
	fullyParallel: true,
	retries: 0,
	forbidOnly: true,
	use: {
		baseURL: ORIGIN,
		browserName: "chromium",
		timezoneId: "America/Los_Angeles",
		locale: "en-US",
		colorScheme: "light",
		reducedMotion: "reduce",
		deviceScaleFactor: 1,
		serviceWorkers: "block",
	},
	projects: [
		{ name: "desktop-light", use: { viewport: { width: 1280, height: 800 }, colorScheme: "light" } },
		{ name: "desktop-dark", use: { viewport: { width: 1280, height: 800 }, colorScheme: "dark" } },
		{ name: "mobile-light", use: { viewport: { width: 375, height: 812 }, isMobile: true, hasTouch: true, colorScheme: "light" } },
		{ name: "mobile-dark", use: { viewport: { width: 375, height: 812 }, isMobile: true, hasTouch: true, colorScheme: "dark" } },
	],
});
