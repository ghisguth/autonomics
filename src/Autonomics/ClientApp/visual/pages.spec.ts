import { bodyFamilies } from "../src/body/bodyFamilies";
import { wellnessFamilies } from "../src/wellness/wellnessFamilies";
import { expectShot, test, themeOf } from "./support/test";

/** The seven routes in the normal scenario, on every project (desktop and mobile, light and dark). */
const pages = [
	["dashboard", "/"],
	["summary", "/summary"],
	["runs", "/runs"],
	["strength", "/strength"],
	["wellness", "/wellness"],
	["body", "/body"],
	["settings", "/settings"],
] as const;

for (const [name, route] of pages) {
	test(name, async ({ page }) => {
		await page.goto(`/autonomics${route}`);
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
		await expectShot(page, name);
	});
}
