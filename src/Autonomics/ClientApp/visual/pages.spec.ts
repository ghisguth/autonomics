import type { Page } from "@playwright/test";
import { bodyFamilies } from "../src/body/bodyFamilies";
import { wellnessFamilies } from "../src/wellness/wellnessFamilies";
import { expect, expectShot, settle, test, themeOf } from "./support/test";

/** The page never scrolls sideways: a wide table scrolls inside its own card (M1.28, M1.37, M1.52). */
async function expectNoSidewaysScroll(page: Page): Promise<void> {
	await settle(page);
	// The viewport size, not `window.innerWidth`: a mobile page that overflows widens its own layout viewport.
	const width = page.viewportSize()?.width ?? 0;
	const scrollWidth = await page.evaluate(() => document.documentElement.scrollWidth);
	expect(scrollWidth, "the page is as wide as the viewport").toBeLessThanOrEqual(width);
}

/** The eight routes in the normal scenario, on every project (desktop and mobile, light and dark). */
const pages = [
	["dashboard", "/"],
	["summary", "/summary"],
	["runs", "/runs"],
	["strength", "/strength"],
	["wellness", "/wellness"],
	["body", "/body"],
	["hypotheses", "/hypotheses"],
	["settings", "/settings"],
] as const;

for (const [name, route] of pages) {
	test(name, async ({ page }) => {
		await page.goto(`/autonomics${route}`);
		await expectNoSidewaysScroll(page);
		await expectShot(page, name);
	});
}

// The first family of each page is the page's own default and is already the `wellness` and `body` shots above.
const families = [
	...wellnessFamilies.slice(1).map((family) => ({ name: `wellness-${family.id}`, url: `/autonomics/wellness?family=${family.id}` })),
	...bodyFamilies.slice(1).map((family) => ({ name: `body-${family.id}`, url: `/autonomics/body?family=${family.id}` })),
];

for (const { name, url } of families) {
	test(name, async ({ page }, testInfo) => {
		test.skip(themeOf(testInfo.project.name) === "dark", "families are shot in the light theme only, to keep the baselines few");
		await page.goto(url);
		await expectNoSidewaysScroll(page);
		await expectShot(page, name);
	});
}

// At a desktop width where tabs + range controls exceed the row, the picker wraps cleanly with no clipped tab.
test("dashboard-wrapped", async ({ page }, testInfo) => {
	test.skip(testInfo.project.name !== "desktop-light", "the wrapped header is shot once in the light theme to keep the baselines few");
	await page.setViewportSize({ width: 960, height: 800 });
	await page.goto("/autonomics/");
	await expectNoSidewaysScroll(page);
	const nav = page.getByRole("navigation", { name: "Views" });
	const range = page.getByRole("group", { name: "Range" });
	const overflow = await nav.evaluate((el) => el.scrollWidth - el.clientWidth);
	expect(overflow, "no tab is clipped at 960px").toBeLessThanOrEqual(0);
	const navBox = await nav.boundingBox();
	const rangeBox = await range.boundingBox();
	expect(navBox && rangeBox && rangeBox.y >= navBox.y + navBox.height - 1, "range controls wrap below the nav row").toBe(true);
	await expectShot(page, "dashboard-wrapped");
});
