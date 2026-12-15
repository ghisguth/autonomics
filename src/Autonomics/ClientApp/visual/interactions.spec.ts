import { ACTIVITY_RUN_ID, ACTIVITY_STRENGTH_ID } from "./fixtures/activity";
import { expect, expectShot, test, themeOf } from "./support/test";

test.use({ scenario: "garmin-expired" });

test("garmin login dialog at the password step", async ({ page }, testInfo) => {
	test.skip(themeOf(testInfo.project.name) === "dark", "the dialog is shot in the light theme only, to keep the baselines few");
	await page.goto("/autonomics/");
	await page.getByRole("button", { name: "Log in" }).click();
	await expect(page.getByLabel("Password")).toBeVisible();
	await expectShot(page, "garmin-login");
});

test.describe("sync-failed", () => {
	test.use({ scenario: "sync-failed" });

	test("sync details sheet", async ({ page }, testInfo) => {
		test.skip(themeOf(testInfo.project.name) === "dark", "the sheet is shot in the light theme only, to keep the baselines few");
		await page.goto("/autonomics/");
		await page.getByRole("button", { name: /Sync failed/ }).click();
		await expect(page.getByRole("dialog", { name: "Last sync" })).toBeVisible();
		await expectShot(page, "sync-details");
	});
});

test.describe("normal", () => {
	test.use({ scenario: "normal" });

	test("strip day tags", async ({ page }, testInfo) => {
		test.skip(themeOf(testInfo.project.name) === "dark", "the tag chips are shot in the light theme only, to keep the baselines few");
		await page.goto("/autonomics/");
		await page.getByRole("button", { name: /^Wed, Nov 4:/ }).click();
		await expect(page.getByRole("group", { name: "Tags for Wed, Nov 4" })).toBeVisible();
		await expectShot(page, "strip-day-tags");
	});

	test("activity drawer at the first run", async ({ page }, testInfo) => {
		test.skip(themeOf(testInfo.project.name) === "dark", "the drawer is shot in the light theme only, to keep the baselines few");
		await page.goto(`/autonomics/runs?activity=${ACTIVITY_RUN_ID}`);
		await expect(page.getByRole("dialog", { name: /^Run ·/ })).toBeVisible();
		await expectShot(page, "activity-run");
	});

	test("activity drawer at the first strength session", async ({ page }, testInfo) => {
		test.skip(themeOf(testInfo.project.name) === "dark", "the drawer is shot in the light theme only, to keep the baselines few");
		await page.goto(`/autonomics/strength?activity=${ACTIVITY_STRENGTH_ID}`);
		await expect(page.getByRole("dialog", { name: /^Strength ·/ })).toBeVisible();
		await expectShot(page, "activity-strength");
	});
});
